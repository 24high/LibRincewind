using System;
using System.Globalization;
using System.IO;
using System.Xml.Linq;

namespace Quantum_Pass_Password_Manager
{
    /// <summary>Where salts, nonces and generated passwords come from.</summary>
    internal enum RngSource
    {
        /// <summary>The operating system CSPRNG. The default: local, fast, and nothing to fail.</summary>
        System,
        /// <summary>A noise source on a serial port, mixed with the OS CSPRNG.</summary>
        Hardware,
        /// <summary>The LFDR quantum RNG web service, mixed with the OS CSPRNG.</summary>
        Quantum
    }

    /// <summary>
    /// The application's own settings, kept per user in %APPDATA%\Quantum Pass\settings.xml.
    /// Nothing secret lives here.
    ///
    /// The RNG plugins read their configuration from appSettings or from environment variables
    /// (see EntropyConditioner.Setting); <see cref="ApplyToPlugins"/> sets the latter for this
    /// process only, so the plugins need no change and no machine-wide setting is touched.
    /// </summary>
    internal sealed class AppSettings
    {
        public const string HardwarePluginFile = "LibRincewindRNG_HardwareRNG.dll";
        public const string QuantumPluginFile = "LibRincewindRNG_QRNG-API.dll";
        public const string DefaultQuantumUrl = "https://lfdr.de/qrng_api/qrng?length={num}&format=BINARY";

        public RngSource Rng = RngSource.System;
        public string HardwarePort = "";
        public int HardwareBaudRate = 9600;
        public string QuantumUrl = DefaultQuantumUrl;

        private static AppSettings current;

        /// <summary>The settings in force, loaded on first use.</summary>
        public static AppSettings Current
        {
            get
            {
                if (current == null) current = Load(DefaultPath);
                return current;
            }
            set { current = value; }
        }

        public static string DefaultPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "Quantum Pass", "settings.xml");
            }
        }

        public AppSettings Clone()
        {
            AppSettings s = new AppSettings();
            s.Rng = Rng;
            s.HardwarePort = HardwarePort;
            s.HardwareBaudRate = HardwareBaudRate;
            s.QuantumUrl = QuantumUrl;
            return s;
        }

        /// <summary>File name of the RNG plugin next to the .exe, or "" for the OS CSPRNG.</summary>
        public string RngPluginFile
        {
            get
            {
                switch (Rng)
                {
                    case RngSource.Hardware: return HardwarePluginFile;
                    case RngSource.Quantum: return QuantumPluginFile;
                    default: return "";
                }
            }
        }

        public string RngLabel
        {
            get
            {
                switch (Rng)
                {
                    case RngSource.Hardware: return "hardware RNG on " + HardwarePort;
                    case RngSource.Quantum: return "quantum RNG";
                    default: return "OS CSPRNG";
                }
            }
        }

        /// <summary>Hands the plugin settings to the plugins through this process's environment.</summary>
        public void ApplyToPlugins()
        {
            Environment.SetEnvironmentVariable("LibRincewind_HardwareRng_Port", HardwarePort);
            Environment.SetEnvironmentVariable("LibRincewind_HardwareRng_BaudRate",
                HardwareBaudRate.ToString(CultureInfo.InvariantCulture));
            Environment.SetEnvironmentVariable("LibRincewind_Qrng_Url",
                string.IsNullOrEmpty(QuantumUrl) ? DefaultQuantumUrl : QuantumUrl);
        }

        /// <summary>Reads the file; a missing or unreadable one gives the defaults.</summary>
        public static AppSettings Load(string path)
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(path)) return s;
                XElement root = XDocument.Load(path).Root;
                if (root == null) return s;

                XElement rng = root.Element("rng");
                if (rng != null)
                {
                    string source = (string)rng.Attribute("source") ?? "";
                    if (source == "hardware") s.Rng = RngSource.Hardware;
                    else if (source == "quantum") s.Rng = RngSource.Quantum;

                    XElement hw = rng.Element("hardware");
                    if (hw != null)
                    {
                        s.HardwarePort = (string)hw.Attribute("port") ?? "";
                        int baud;
                        if (int.TryParse((string)hw.Attribute("baud") ?? "", NumberStyles.Integer,
                                         CultureInfo.InvariantCulture, out baud) && baud > 0)
                            s.HardwareBaudRate = baud;
                    }
                    XElement q = rng.Element("quantum");
                    if (q != null)
                    {
                        string url = (string)q.Attribute("url");
                        if (!string.IsNullOrEmpty(url)) s.QuantumUrl = url;
                    }
                }
            }
            catch (Exception)
            {
                // A damaged settings file must not keep the vault from opening; the defaults
                // (OS CSPRNG) are the safe choice.
                return new AppSettings();
            }
            return s;
        }

        public void Save(string path)
        {
            string source = Rng == RngSource.Hardware ? "hardware" : Rng == RngSource.Quantum ? "quantum" : "system";
            XDocument doc = new XDocument(
                new XElement("quantumPassSettings", new XAttribute("version", "1"),
                    new XElement("rng", new XAttribute("source", source),
                        new XElement("hardware",
                            new XAttribute("port", HardwarePort ?? ""),
                            new XAttribute("baud", HardwareBaudRate.ToString(CultureInfo.InvariantCulture))),
                        new XElement("quantum", new XAttribute("url", QuantumUrl ?? "")))));

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            doc.Save(temp);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
