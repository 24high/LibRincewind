# Builds and runs the LibRincewind test suite.
#
#   .\Tests\run-tests.ps1                         # Release build, run all checks
#   .\Tests\run-tests.ps1 -Dotnet C:\sdk\dotnet.exe
#   .\Tests\run-tests.ps1 -Golden                 # print the values the regression vectors pin
#   .\Tests\run-tests.ps1 -InMemory               # see below
#
# The exit code is the number of failed checks (0 = all passed).
#
# -InMemory: Windows Smart App Control / application control policies refuse to load
# unsigned DLLs that were just built, so the test program cannot start against them. This
# mode compiles the sources in memory instead (Add-Type, C# 5, like the UI harness) and
# references the real Argon2id package from the NuGet cache. Plugins loaded from disk
# (ChaCha20) stay blocked there; those checks are reported as SKIP, not as passed. The
# mode is chosen automatically when the built library cannot be loaded.
param(
    [string]$Dotnet = "dotnet",
    [string]$Configuration = "Release",
    [switch]$Golden,
    [switch]$InMemory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $PSScriptRoot "LibRincewind.Tests\LibRincewind.Tests.csproj"
$bin = Join-Path $PSScriptRoot "LibRincewind.Tests\bin\$Configuration"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

# The build also restores the packages the in-memory run references.
& $Dotnet build $project -c $Configuration -v minimal
if ($LASTEXITCODE -ne 0) { Write-Error "Build failed."; exit 1000 }

if (-not $InMemory) {
    try { [Reflection.Assembly]::LoadFrom((Join-Path $bin "LibRincewind_4.7.2.dll")) | Out-Null }
    catch {
        Write-Warning ("The built library cannot be loaded (" + $_.Exception.GetBaseException().Message.Trim() +
                       "); running in memory instead.")
        $InMemory = $true
    }
}

$arguments = @()
if ($Golden) { $arguments = @('--golden') }

if (-not $InMemory) {
    & (Join-Path $bin "LibRincewind.Tests.exe") @arguments
    exit $LASTEXITCODE
}

# ------------------------------------------------------------------ in memory ---
$nuget = Join-Path $env:USERPROFILE ".nuget\packages"
$packages = @(
    "system.runtime.compilerservices.unsafe\4.5.3\lib\net461\System.Runtime.CompilerServices.Unsafe.dll",
    "system.buffers\4.5.1\lib\net461\System.Buffers.dll",
    "system.numerics.vectors\4.5.0\lib\net46\System.Numerics.Vectors.dll",
    "system.memory\4.5.5\lib\net461\System.Memory.dll",
    "konscious.security.cryptography.blake2\1.1.1\lib\net46\Konscious.Security.Cryptography.Blake2.dll",
    "konscious.security.cryptography.argon2\1.3.1\lib\net46\Konscious.Security.Cryptography.Argon2.dll"
) | ForEach-Object { Join-Path $nuget $_ }

$loaded = [Reflection.Assembly[]]@($packages | ForEach-Object { [Reflection.Assembly]::LoadFrom($_) })

# No app.config in powershell.exe, so no binding redirects: resolve by simple name. In C#,
# not as a script block: Argon2id resolves from worker threads, where a script block
# handler cannot run.
Add-Type -TypeDefinition @'
using System;
using System.Reflection;
public static class LibRincewindTestResolver
{
    public static void Install(Assembly[] assemblies)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate (object s, ResolveEventArgs e)
        {
            string name = new AssemblyName(e.Name).Name;
            foreach (Assembly a in assemblies) if (a.GetName().Name == name) return a;
            return null;
        };
    }
}
'@
[LibRincewindTestResolver]::Install($loaded)

$qp = Join-Path $root "Quantum Pass Password Manager"
$sources = @(
    "LibRincewind_4.7.2\LibRincewind_4.7.2\CRincewind.cs",
    "LibRincewind_4.7.2\LibRincewind_4.7.2\SecretMemory.cs",
    "LibRincewindPlugin_4.7.2\IPlugin.cs",
    "LibRincewindPlugin_4.7.2\CCryptData.cs",
    "LibRincewindHoney\PasswordDte.cs",
    "LibRincewindHoney\UniformDte.cs",
    "LibRincewindHoney\ConditionedDte.cs",
    "LibRincewindHoney\SecretShape.cs",
    "LibRincewindHoney\HoneyVault.cs",
    "Quantum Pass Password Manager\AppSettings.cs",
    "Quantum Pass Password Manager\Globals.cs",
    "Quantum Pass Password Manager\Metro.cs",
    "Quantum Pass Password Manager\SecureField.cs",
    "Quantum Pass Password Manager\Vault.cs",
    "Quantum Pass Password Manager\VaultCrypto.cs",
    "Tests\LibRincewind.Tests\Harness.cs",
    "Tests\LibRincewind.Tests\CoreTests.cs",
    "Tests\LibRincewind.Tests\HoneyTests.cs",
    "Tests\LibRincewind.Tests\VaultTests.cs"
) | ForEach-Object { Join-Path $root $_ }

$refs = @("System.Windows.Forms", "System.Drawing", "System.Xml", "System.Xml.Linq", "System.Security",
          "System.Core", "System.Numerics", "System.Configuration") + $packages
# Only part of the app is compiled, so some UI fields look unused: warnings are not errors here.
Add-Type -Path $sources -ReferencedAssemblies $refs -IgnoreWarnings

$env:LIBRINCEWIND_TEST_PLUGINS = $bin
$harness = [AppDomain]::CurrentDomain.GetAssemblies() |
    ForEach-Object { $_.GetType('LibRincewind.Tests.Harness', $false) } | Where-Object { $_ } | Select-Object -First 1
$failures = $harness.GetMethod('RunAll').Invoke($null, @(, [string[]]$arguments))
exit $failures
