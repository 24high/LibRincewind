# LibRincewind (RW6) gegen Quantengegner mit beliebig vielen Qubits — Beweis und Widerlegung

Geprüft: `LibRincewind_4.7.2/CRincewind.cs` (Envelope `RW6`), `LibRincewindHoney/` und
die Nutzung in `Quantum Pass Password Manager/`. Alle Aussagen sind mathematisch
hergeleitet, aber nicht maschinell verifiziert.

*Nachtrag:* Seit der Analyse schreibt die Bibliothek Envelopes im Format `RW7`. Es
unterscheidet sich von RW6 nur darin, wie die beiden Passwort-Hälften vor Argon2id
verbunden werden (§9.1). Die Sätze T1–T5 gelten für RW7 unverändert. Die Nebenbefunde
aus §9 sind dort mit ihrem Stand vermerkt.

## 0. Ergebnis in Kürze

| # | Aussage | Status |
|---|---|---|
| L1 | Bei einem unbeschränkten Gegner bringt ein Quantencomputer **keinen** Vorteil gegenüber einem unbeschränkten klassischen Gegner. Beliebig viele Qubits machen den Gegner faktisch unbeschränkt. | **bewiesen** |
| T1 | **Ununterscheidbarkeit** (IND / semantische Sicherheit) gegen unbeschränkte Gegner | **widerlegt**: Vorteil ≥ 1 − \|𝒦\|/(95ⁿ−1), also ≈ 1, sobald der Klartext länger als das Master-Passwort ist |
| T2a | **Schlüsselverbergung** bei gleichverteiltem Klartext: der Chiffretext ist stochastisch unabhängig vom Passwort | **bewiesen** (perfekt, informationstheoretisch, gilt für jede Qubit-Zahl) |
| T2b | **Klartext-Wiederherstellung** bei gleichverteiltem Klartext: Erfolg = Ratewahrscheinlichkeit des Passworts, exakt | **bewiesen**. Das ist aber nur so gut wie das Passwort selbst. |
| T3 | Klartext-Wiederherstellung bei **strukturiertem** Klartext (z. B. gespeicherte Passwörter wie in Quantum Pass) | **widerlegt**: Der Schlüssel ist eindeutig erkennbar, im Tresor mit mehreren Einträgen exponentiell sicher |
| T4 | HoneyVault/DTE | **auf die DTE-Güte ε reduziert** (bewiesen); ε ist laut eigener Messung nicht klein, daher **kein Sicherheitsbeweis möglich** |
| T5 | IND-CCA (aktive Angriffe) | **widerlegt** (Formbarkeit; so dokumentiert) |

**Gesamturteil:** Die Behauptung „sicher gegen Quantencomputer mit beliebiger
Qubit-Anzahl“ ist im üblichen Sinn (IND-CPA) **widerlegt**. Das liegt nicht an einer
Quanteneigenschaft: Schon ein unbeschränkter *klassischer* Gegner bricht das Schema
(Shannon). Beweisbar übrig bleibt genau eine Garantie, und sie ist die Kernidee der
Bibliothek: **Bei gleichverteiltem Klartext verrät der Chiffretext nichts über das
Passwort, auch einem Gegner mit beliebig vielen Qubits nicht.** Mehr als die
Ratewahrscheinlichkeit des Passworts schützt sie aber nicht.

---

## 1. Formalisierung des Schemas

Sei $\Sigma = \mathbb{Z}_{95}$ (die druckbaren ASCII-Zeichen `0x20..0x7E`, um 32
verschoben). Addition auf $\Sigma^n$ ist komponentenweise mod 95.

* **Öffentliche Parameter** $\mathsf{pub} = (s_1, s_2, iv, \theta)$: die Salze, das IV und
  die Argon2id-Kosten. Sie werden bei jeder Verschlüsselung frisch und unabhängig
  von Schlüssel und Klartext gezogen und stehen im Envelope (`CRincewind.cs:376-381`).
* **Schlüssel** $K$ mit einer Verteilung über eine Menge $\mathcal{K}$. In der Bibliothek ist
  $K = (pw_1, pw_2)$. In Quantum Pass sind es die beiden Hälften *eines*
  Master-Passworts (`Globals.cs:63-69`), also $|\mathcal K|$ = Anzahl möglicher
  Master-Passwörter.
  Definiere $w_K := \max_k \Pr[K=k]$ und $H_\infty(K) := -\log_2 w_K$.
* **Schlüsselstrom** $G(k,\mathsf{pub}) \in \Sigma^n$: die deterministische Funktion
  `DeriveDigits`, also Argon2id → HMAC-SHA256 → Plugin-Mix → AES-256-CTR mit
  Rejection Sampling (`CRincewind.cs:463-551`).
* **Verschlüsselung** $\mathrm{Enc}_k(m;\mathsf{pub}) = m + G(k,\mathsf{pub})$,
  **Entschlüsselung** $\mathrm{Dec}_k(c;\mathsf{pub}) = c - G(k,\mathsf{pub})$
  (`CRincewind.cs:304`, `:356`).

Bei $q$ Nachrichten unter demselben $K$ (ein Tresor) fasst man alles zu einem Vektor
der Gesamtlänge $N=\sum_j n_j$ zusammen, mit
$G(K,\mathsf{pub}_1..\mathsf{pub}_q)$. Alle Sätze unten gelten dann wörtlich mit $N$
statt $n$.

Für die informationstheoretischen Aussagen spielt **keine** Eigenschaft von Argon2id,
AES, HMAC oder den Plugins eine Rolle. $G$ ist einfach *irgendeine* Funktion.

## 2. Angreifermodell: „beliebig viele Qubits“

Ein Gegner mit beliebig vielen Qubits kann jeden Kandidatenschlüssel auf einem eigenen
Register auswerten. Das gesamte Schlüsselraum-Durchsuchen dauert dann so lange wie
*eine* Argon2id-Auswertung. Speicherhärte hilft nicht, weil Speicher per Annahme
unbegrenzt ist. Die richtige Modellierung ist daher der **rechnerisch unbeschränkte
Gegner**. Satz L1 zeigt, dass es dann gleichgültig ist, ob er quanten- oder klassisch
rechnet.

**Lemma L1 (Quantenvorteil verschwindet bei klassischer Eingabe).** Sei $V$ die
Sicht des Gegners (ein klassischer Bitstring, hier $(\mathsf{pub},c)$) und $Y$ die
Zielgröße (Klartext, Schlüssel oder Bit $b$). Für jeden Quantenalgorithmus $A$ mit
beliebig vielen Qubits, Ancillas, Unitären und Messungen gilt

$$\Pr[A(V)=Y] \;\le\; \sum_v \max_y P_{VY}(v,y),$$

und Gleichheit erreicht die deterministische klassische MAP-Regel
$v\mapsto\arg\max_y P_{VY}(v,y)$.

*Beweis.* $A$ startet im Zustand $|v\rangle|0\cdots0\rangle$, der nur von $v$ abhängt.
Nach der Born-Regel induziert $A$ eine bedingte Ausgabeverteilung $Q(y\mid v)$ mit
$\sum_y Q(y\mid v)=1$. Damit ist
$\Pr[A(V)=Y]=\sum_{v,y}P_{VY}(v,y)\,Q(y\mid v)\le\sum_v\max_y P_{VY}(v,y)$,
denn für festes $v$ ist das eine Konvexkombination der Werte $P_{VY}(v,\cdot)$. ∎

Genauso ist der optimale Unterscheidungsvorteil zwischen zwei Verteilungen klassischer
Daten deren statistischer Abstand, ob quanten oder nicht. **Quantencomputer
verändern deshalb keine der folgenden informationstheoretischen Aussagen, weder zum
Guten noch zum Schlechten.**

(Modelle mit Superpositions-Zugriff auf ein Verschlüsselungsorakel, IND-qCPA, sind
strenger als IND-CPA. Da schon IND-CPA fällt, fallen sie mit.)

---

## 3. Satz T1 — Widerlegung der semantischen Sicherheit

**Satz T1.** Im IND-CPA-Spiel gibt es für jede endliche Menge $T\subseteq\mathcal K$ einen
(unbeschränkten) Gegner mit

$$\mathrm{Adv} := \Pr[b'=0\mid b=0]-\Pr[b'=0\mid b=1] \;\ge\; \Pr[K\in T]-\frac{|T|}{95^n-1}.$$

*Gegner.* Wähle $m_0 := 0^n$ und $m_1$ gleichverteilt aus $\Sigma^n\setminus\{m_0\}$.
Nach Erhalt von $(\mathsf{pub},c)$: Gib $b'=0$ aus genau dann, wenn
$\exists k\in T:\ c-G(k,\mathsf{pub})=m_0$.

*Beweis.*
**Fall $b=0$:** $c=m_0+G(K,\mathsf{pub})$. Ist $K\in T$, so ist $k=K$ ein Zeuge.
Also $\Pr[b'=0\mid b=0]\ge\Pr[K\in T]$.
**Fall $b=1$:** $c=m_1+G(K,\mathsf{pub})$, und $b'=0$ gilt genau dann, wenn
$m_1 = m_0+G(k,\mathsf{pub})-G(K,\mathsf{pub})$ für ein $k\in T$. Halte $K,\mathsf{pub}$
fest. $m_1$ ist davon unabhängig und gleichverteilt auf $95^n-1$ Werten. Jedes $k$
liefert genau einen festen Zielwert, und $k=K$ liefert $m_0$, den $m_1$ nie annimmt.
Mit der Union-Schranke folgt $\Pr[b'=0\mid b=1]\le |T|/(95^n-1)$. ∎

Der Satz braucht **keinerlei Annahme** über $G$, insbesondere kein Random-Oracle-Modell.

**Korollar (Quantum Pass).** Besteht das Master-Passwort aus höchstens $L$ druckbaren
ASCII-Zeichen, dann ist $|\mathcal K|\le\sum_{\ell\le L}95^\ell<\tfrac{95}{94}95^L$. Mit
$T=\mathcal K$ und Gesamtklartextlänge $N\ge L+2$ gilt

$$\mathrm{Adv}\;\ge\;1-\tfrac{95}{94}\cdot\frac{95^L}{95^{L+2}-1}\;>\;0{,}9998.$$

Schon zwei Tresoreinträge mit zusammen mehr Zeichen als das Master-Passwort reichen
also für einen fast perfekten Unterscheider. Das ist Shannons Satz in konkreter Form:
Perfekte Geheimhaltung verlangt $H(K)\ge H(M)$, und ein Passwort ist kürzer als ein
Tresor.

**Was der Gegner tatsächlich lernt:** $M\in\{c-G(k,\mathsf{pub}):k\in\mathcal K\}$. Der
Klartext liegt also in einer Menge von höchstens $|\mathcal K|$ Kandidaten statt in
$95^N$ Möglichkeiten.

---

## 4. Satz T2 — Beweis: Schlüsselverbergung bei gleichverteiltem Klartext

**Satz T2.** Sei $M$ gleichverteilt auf $\Sigma^n$ und unabhängig von $(K,\mathsf{pub})$.
Dann gilt für **jeden** Gegner, auch einen mit beliebig vielen Qubits und beliebiger
Laufzeit:

**(a) Schlüsselverbergung.** $\Pr[K=k\mid \mathsf{pub},c]=\Pr[K=k]$ für alle $k$. Insbesondere
gibt jeder Gegner $K$ mit Wahrscheinlichkeit höchstens $w_K$ aus.

**(b) Klartext-Wiederherstellung, exakt.**

$$\max_A\Pr[A(\mathsf{pub},c)=M] \;=\; \mathbb E_{\mathsf{pub}}\big[\omega(\mathsf{pub})\big],\qquad
\omega(\mathsf{pub}) := \max_{d\in\Sigma^n}\Pr_K\!\big[G(K,\mathsf{pub})=d\big],$$

und es gilt $w_K\le\omega(\mathsf{pub})\le 1$. Gleichheit $\omega(\mathsf{pub})=w_K$ gilt,
wenn $G(\cdot,\mathsf{pub})$ auf dem Träger von $K$ injektiv ist.

*Beweis.*
(a) $\Pr[c\mid k,\mathsf{pub}]=\Pr[M=c-G(k,\mathsf{pub})]=95^{-n}$ hängt nicht von $k$ ab.
Mit Bayes folgt $\Pr[k\mid\mathsf{pub},c]=\Pr[k]$. Die Schranke folgt aus Lemma L1 mit
$Y=K$.

(b) Nach Lemma L1 ist die MAP-Regel optimal. Es gilt
$P(\mathsf{pub},c,m)=P(\mathsf{pub})\cdot95^{-n}\cdot\Pr_K[G(K,\mathsf{pub})=c-m]$.
Substituiert man $d=c-m$, wird $\max_m$ zu $\max_d$, und dieser Wert hängt nicht von
$c$ ab:

$$\sum_c\max_m P(\mathsf{pub},c,m)=P(\mathsf{pub})\cdot95^{-n}\cdot\sum_{c}\omega(\mathsf{pub})=P(\mathsf{pub})\,\omega(\mathsf{pub}).$$

Summieren über $\mathsf{pub}$ ergibt die Behauptung. $\omega\ge w_K$ gilt, weil
$d=G(k^*,\mathsf{pub})$ für den wahrscheinlichsten Schlüssel $k^*$ schon Masse $\ge w_K$
trägt. Bei Injektivität ist jede Faser ein einzelner Schlüssel. ∎

**Bemerkungen.**
* Injektivität von $G$ ist für das konkrete Argon2id/AES-Konstrukt nicht beweisbar.
  Kollisionen können $\omega$ nur vergrößern. Idealisiert man $G$ als Zufallsfunktion,
  ist $G$ auf $\mathcal K$ mit Wahrscheinlichkeit $\ge 1-|\mathcal K|^2/(2\cdot95^n)$
  injektiv.
* **Grover ist hier wirkungslos.** Nach (a) gibt es kein Prädikat, das den richtigen
  Schlüssel auszeichnet, also nichts, wonach eine Quantensuche suchen könnte.
* **Die Garantie ist nicht stärker als das Passwort.** Bei einem menschlichen
  Master-Passwort mit $w_K\approx2^{-20}$ rekonstruiert ein Gegner $M$ mit
  Wahrscheinlichkeit $\approx2^{-20}$. Das gilt mit und ohne Quantencomputer, weil er
  einfach das wahrscheinlichste Passwort einsetzt.
* Satz T2 verträgt sich mit Satz T1. T2 sagt, der Gegner kann unter den
  $\le|\mathcal K|$ Kandidaten den richtigen nicht erkennen. T1 sagt, er kann
  feststellen, ob ein *vorgegebener* Klartext unter den Kandidaten ist.

---

## 5. Satz T3 — Widerlegung für strukturierte Klartexte (gespeicherte Passwörter)

Quantum Pass hat gespeicherte Passwörter bis zur Umstellung in Abschnitt 11 **direkt**
verschlüsselt, ohne DTE (`Cipher.encryptString(plaintext, …)`). Der Klartext ist dann nicht
gleichverteilt.

**Modell.** Für die Werte $G(k,\mathsf{pub})$, $k\in\mathcal K$, wird angenommen, dass sie
unabhängig und gleichverteilt sind (Random-Oracle-Idealisierung von
Argon2id/HMAC/AES-CTR). Diese Annahme ist für das Schema *günstig*: Ein reales $G$ mit
Struktur würde den Angriff höchstens leichter machen. Der $j$-te Eintrag $M_j$ habe
den Träger $\mathcal M_j\subseteq\Sigma^{n_j}$ mit Dichte $\rho_j := |\mathcal M_j|/95^{n_j}$.

**Satz T3.** Bei einem Tresor mit $q$ Einträgen unter demselben Master-Passwort sei
$C=\{k\in\mathcal K:\ c_j-G(k,\mathsf{pub}_j)\in\mathcal M_j\ \forall j\}$. Dann

$$\Pr\big[C=\{K\}\big]\;\ge\;1-(|\mathcal K|-1)\prod_{j=1}^q\rho_j.$$

Ist $C=\{K\}$, gewinnt der Gegner Schlüssel und alle Klartexte mit
Wahrscheinlichkeit 1.

*Beweis.* $K\in C$ gilt immer. Für $k\neq K$ ist $G(k,\mathsf{pub}_j)$ gleichverteilt und
unabhängig von $(M_j, G(K,\mathsf{pub}_j))$. Also ist
$c_j-G(k,\mathsf{pub}_j)$ gleichverteilt auf $\Sigma^{n_j}$ und liegt mit
Wahrscheinlichkeit $\rho_j$ in $\mathcal M_j$, unabhängig über $j$. Die Union-Schranke
über die $|\mathcal K|-1$ falschen Schlüssel liefert die Aussage. ∎

**Zahlenbeispiel.** Ein Eintrag aus 10 Kleinbuchstaben und Ziffern hat
$\rho=36^{10}/95^{10}\approx2^{-14}$. Ein Master-Passwort mit 40 Bit Entropie fällt dann
nach 3 solchen Einträgen mit Wahrscheinlichkeit $\ge 1-2^{40-42}=0{,}75$. Nach 5
Einträgen sind es $\ge1-2^{-30}$. Jeder weitere Eintrag dieser Art verkleinert die
Fehlerschranke um den Faktor $\approx2^{14}$.

**Quantenrelevanz (auch für beschränkte Gegner).** Das Prädikat „alle Kandidaten
liegen in $\mathcal M_j$“ ist effizient prüfbar. Grover findet $K$ also mit
$\approx\tfrac{\pi}{4}\sqrt{|\mathcal K|}$ Auswertungen von $G$. Mit beliebig vielen
Qubits geht es in der Tiefe einer einzigen Auswertung.

Das deckt sich mit der Messung im Code selbst: Englischer Klartext landet auf Rang 1
von 3001 (`CRincewind.cs:56-58`), Passwörter ohne DTE auf Rang 1 in 31 von 32 Fällen
(`LibRincewindHoney/README.md`).

---

## 6. Satz T4 — HoneyVault/DTE: Reduktion auf die DTE-Güte

Sei $S=\mathrm{encode}(M)\in\Sigma^{144}$ der Seed und
$\varepsilon:=\mathrm{SD}(S,U_{\Sigma^{144}})$ sein statistischer Abstand zur
Gleichverteilung. Es gelte $\mathrm{decode}(\mathrm{encode}(m))=m$.

**Satz T4.** Für jeden Gegner, auch mit beliebig vielen Qubits:

1. $\Pr[A\text{ gibt }K\text{ aus}]\le w_K+\varepsilon$.
2. $\Pr[A\text{ gibt }M\text{ aus}]\le p^\star+\varepsilon$. Dabei ist $p^\star$ der optimale
   Erfolg im Idealfall $S\sim U$:
   $p^\star=\mathbb E_{\mathsf{pub}}\sum_c95^{-N}\max_m\sum_k\Pr[K=k]\,
   \mathbf 1[\mathrm{decode}(c-G(k,\mathsf{pub}))=m]\ \ge\ \max(w_K,\,w_M)$.
3. Für $q$ unabhängig kodierte Einträge gelten die Schranken mit $q\varepsilon$ statt $\varepsilon$.

*Beweis.* Die Sicht $(\mathsf{pub},c)$ ist eine Funktion von $(S,K,\mathsf{pub})$. Ersetzt man
$S$ durch $U$, ändert sich jede Erfolgswahrscheinlichkeit um höchstens $\varepsilon$
(Datenverarbeitungsungleichung). Im Idealfall gilt Satz T2(a). Für (2) setzt man
$P(\mathsf{pub},c,m)$ wie in T2(b) ein. Die untere Schranke folgt, weil man $k^\star$
einsetzen oder das häufigste $m$ raten kann. (3) folgt per Hybridargument. ∎

**Warum daraus kein Sicherheitsbeweis wird:**
* Nach Datenverarbeitung gilt $\varepsilon\ge\mathrm{SD}(M,\mathrm{decode}(U))$. Der im
  README gemessene Rang-Angriff (mittlerer Rang 100 statt ideal 201 von 401) ist ein
  konkreter Unterscheider zwischen echten Passwörtern und dekodierten Ködern. Also ist
  $\varepsilon$ **nicht vernachlässigbar**. Ein unbeschränkter Gegner, der die echte
  Passwortverteilung kennt, erreicht den optimalen Test.
* Die Schranke wächst mit $q$. Gegen Tresore mit vielen Einträgen sind Honey-Verfahren
  genau so gebrochen worden (Chatterjee et al. 2015; Golla et al. 2016).
* $w_M$ ist für echte Passwörter groß (häufigste Passwörter ≈ 1 %). Diese Schranke
  kann keine Verschlüsselung unterbieten.
* Quantum Pass verwendet den Kodierer seit der Umstellung in Abschnitt 11 für
  eingetippte Passwörter.

---

## 7. Satz T5 — aktive Angriffe

Das Schema ist **formbar**: $c+\delta$ entschlüsselt zu $m+\delta$. Ein Gegner mit
Entschlüsselungsorakel ändert ein Zeichen und fragt nach dem Ergebnis. Damit ist
IND-CCA mit Vorteil 1 gebrochen, klassisch wie quanten. Das ist im Code als bewusster
Kompromiss dokumentiert (`CRincewind.cs:68-73`).

---

## 8. Rechnerische (realistische) Quantensicherheit

Gilt „beliebig viele Qubits“ nicht wörtlich, sondern für einen großen, aber
*beschränkten* Quantenrechner:

* **Keine Shor-Angriffsfläche.** Das Schema enthält keinerlei Public-Key-Kryptographie
  (kein RSA, kein ECC, kein Diffie-Hellman).
* **AES-256, HMAC-SHA256, Argon2id:** Bekannt ist höchstens Grovers quadratischer
  Speedup. Interne Schlüssel mit 256 Bit behalten damit ≈ 128 Bit. Einen *Beweis*
  gibt es hierfür nicht, auch klassisch nicht, nur Annahmen.
* **Engpass ist das Passwort.** Bei strukturiertem Klartext (T3) kostet ein
  Quantenangriff ≈ $2^{H(K)/2}$ Argon2id-Auswertungen. Für $\lambda$ Bit
  Post-Quanten-Sicherheit braucht das Master-Passwort grob
  $H(K)\gtrsim2\lambda-\log_2(\text{Argon2id-Schaltungskosten})$ Bit Entropie. Das sind
  deutlich über 128 Bit, weit jenseits menschlicher Passwörter.
* Bei gleichverteiltem Klartext (T2) gibt es *kein* Grover-Prädikat. Dort ist der
  Angriff schlicht Raten, mit Erfolg $w_K$ pro Versuch.

---

## 9. Nebenbefunde im Code

1. **Falsche Annahme zum Trennzeichen** — *behoben (Envelope `RW7`)*. RW6 verband die
   beiden Passwort-Hälften mit `0x1F` und begründete das mit „0x1F cannot occur in UTF-8
   text data“. Das stimmt nicht: U+001F ist ein gültiges Zeichen und wird als Byte `0x1F`
   kodiert, deshalb kollidierten `("a\u001Fb","c")` und `("a","b\u001Fc")`. RW7 stellt
   jeder Hälfte ihre Länge voran (4 Byte Big-Endian): `len(a) | a | len(b) | b`. Das ist
   für jedes Paar eindeutig. Die KdfParams tragen dafür das Suffix `;pw=len`, und Tag und
   Suffix müssen zusammenpassen, sonst gilt der Datensatz als fehlerhaft. Ein solcher
   Fehler ist kein Schlüsseltest, weil er unter jedem Kandidaten gleich ausfällt.
   RW6-Envelopes werden weiter gelesen; geschrieben wird nur RW7. Getestet wird beides
   (`Tests/`, Abschnitt 11.4).
2. **Längenleck** — *inhärent, bewusst nicht „behoben“*. $|c|=|m|$, also verrät ein
   Envelope die Länge seines Klartexts. Ein Längenfeld oder Padding würde daran nichts
   bessern. Ein Padding müsste sich beim Entschlüsseln entfernen lassen. Dann wäre die
   Länge nach dem Entfernen unter dem richtigen Schlüssel „richtig“ und unter falschen
   Schlüsseln zufällig, und genau dieser Unterschied ist ein Schlüsselsignal. In Quantum
   Pass ist die Länge in allen drei Fällen unschädlich:
   - `plain` (generiert): Der Inhalt ist gleichverteilt, die Länge hat der Nutzer gewählt.
   - `uniform`: Die Länge steht ohnehin als Metadatum in der Datei, und die Köder haben
     dieselbe.
   - `dte`: Der Envelope enthält einen Seed fester Blocklänge; die Länge des Passworts
     ist darin nicht sichtbar.
3. **Ungenauer Kommentar** — *behoben*. Der Kommentar sagte „the IV is in the KDF
   salt“. Tatsächlich geht das IV über HMAC in `Kcore` ein (`SubKey`), nicht in das
   Argon2id-Salz. Er ist korrigiert, ebenso die Beschreibung des Schlüsselplans an
   `DeriveDigits`.
4. **„Quantum“-RNG ohne Vertraulichkeitsgewinn** — *Standard umgestellt*. Salze und IVs
   sind öffentlich. Ihre Herkunft beeinflusst nur deren Eindeutigkeit, und die sichert
   der OS-CSPRNG. Quantum Pass nutzt ihn jetzt standardmäßig. Unter *Settings* lassen
   sich der Hardware-RNG (serieller Port) oder der Quanten-RNG (LFDR) wählen
   (Abschnitt 11.3). Beide werden mit dem OS-CSPRNG gemischt und nie allein verwendet.
   Fällt eine gewählte Quelle aus, wechselt nichts stillschweigend; der Nutzer entscheidet.
5. **Keystream in statischen Feldern** — *behoben*. `CRincewind.rotations` und
   `rotationsDec` hielten den Keystream der letzten Operation für Diagnosezwecke.
   Keystream plus Chiffrat ergibt den Klartext, also lag jedes zuletzt ver- oder
   entschlüsselte Passwort faktisch offen im Speicher. Die Felder werden nicht mehr
   beschrieben.

## 10. Was beweisbar sicher wäre

Satz T1 zeigt: Ohne einen Schlüssel, der mindestens so viel Entropie hat wie alle
geschützten Daten zusammen, ist IND-Sicherheit gegen unbeschränkte Gegner
**unmöglich**. Das gilt für *jedes* Verfahren, nicht nur für LibRincewind. Gegen
Quantengegner mit beliebig vielen Qubits gibt es deshalb nur zwei ehrliche Optionen:

* **One-Time-Pad** mit echtem Zufallsschlüssel ≥ Klartextlänge, nie wiederverwendet.
  Beweisbar perfekt, aber unpraktisch für einen Passwortmanager.
* **Rechnerische Sicherheit** (Abschnitt 8) mit einem Master-Passwort sehr hoher
  Entropie oder einem zufälligen 256-Bit-Schlüssel aus einer Schlüsseldatei. Das ist
  nicht beweisbar, gilt aber nach heutigem Wissen als quantenresistent.

Für den Passwortmanager wiegt T3 am schwersten. Wer überhaupt eine Restgarantie will,
muss gespeicherte Passwörter vor der Verschlüsselung kodieren (HoneyVault, T4) oder
sie selbst zufällig erzeugen, damit Satz T2 greift. Quantum Pass macht seit Abschnitt
11 beides.

## 11. Umstellung von Quantum Pass

Quantum Pass wählt beim Speichern je Eintrag den Kodierer, dessen Köder genauso
verteilt sind wie das echte Secret (`VaultCrypto.Store`, `SaveEntry` in `Form1.cs`):

| Eintrag | Speicherung | Köder bei falschem Master-Passwort | Garantie |
|---|---|---|---|
| Mit „Generate“ erzeugt, unverändert | `plain`: direkt | gleichverteilt über alle 95 Zeichen, gleiche Länge | Satz T2, exakt |
| Eingetippt, erkannt oder markiert als **zufällig** | `uniform`: `UniformDte` über das kleinste passende Alphabet | Zufalls-String mit gleichem Alphabet, gleicher Länge, gleichem Erkennungsergebnis | Satz T2 über $A^L$, bis auf $< 2^{-40}$ (11.1) |
| Eingetippt, erkannt oder markiert als **menschlich** (≤ 64 Zeichen) | `dte`: `PasswordDte` | plausibles Menschenpasswort mit gleichem Erkennungsergebnis | Satz T4: so gut wie der Kodierer |
| Menschlich, länger als 64 Zeichen | `uniform`, nur nach Warnung | Zufalls-String | keine echte; die Warnung sagt das |

**Der Fehler der ersten Fassung:** Jedes eingetippte Passwort lief durch `PasswordDte`.
Dessen Köder sehen aus wie `monkey2004`. Ein eingetipptes *zufälliges* Secret (ein
Hex-Token, eine lange Zahl, `x7#Kp!2qZw`) fiel unter ihnen auf, und damit der richtige
Schlüssel. Es gilt dieselbe Regel wie für generierte Passwörter: Was ein falscher
Schlüssel liefert, muss so verteilt sein wie die echten Secrets dieses Eintrags.

**Erkennung** (`SecretShape.LooksRandom`, Version 1): Passt das Passwort auf eine
strukturierte Vorlage des DTE (Wörter, Jahreszahlen, gängige Ziffernfolgen), gilt es als
menschlich. Sonst gilt es als zufällig bei ≥ 8 Ziffern; bei ≥ 12 Buchstaben einer
Schreibweise mit unter 30 % Vokalen; oder wenn es mindestens 60 % so oft zwischen
Zeichenklassen wechselt wie ein Zufalls-String über demselben Alphabet. Ein großer
Wortanfang und Leetspeak im Wort zählen dabei nicht als Wechsel. Unter 8 Zeichen gilt
alles als menschlich. Die Erkennung ist nur ein Vorschlag. Der Nutzer kann ihn in der
Oberfläche umschalten („Treat as random“ / „Treat as human-chosen“).

### 11.1 Zufalls-Secrets und öffentliche Metadaten

**`UniformDte`.** Es gibt 11 feste Alphabete: `digits`, `hex`, `HEX`, `lower`, `upper`,
`lower-digits`, `upper-digits`, `letters`, `alnum`, `base64url` und `printable`. Sei
$M = |A|^L$ und $N$ der Rang des Secrets in $A^L$. Die Seed-Länge $n$ ist das kleinste
$n$ mit $95^n \ge M$, plus 8. Kodiert wird $S = kM + N$ mit $k$ gleichverteilt aus
$[0, \lfloor 95^n/M \rfloor)$, zur Basis 95. Dekodiert wird $N = S \bmod M$; das ist
total. Ein gleichverteilter Seed (falscher Schlüssel) ergibt ein Element von $A^L$, das
höchstens $M/95^n \le 95^{-8}$ von der Gleichverteilung abweicht.

**Das reicht nicht allein.** Alphabet, Länge und Erkennungsergebnis stehen im Klartext
in der Datei. Das ist kein Schlüsseltest, denn sie sind unter jedem Kandidaten gleich.
Ein Angreifer kann aber jeden Köder gegen sie prüfen. Ein echtes `base64url`-Secret
enthält per Konstruktion `-` oder `_`, sonst wäre es unter `alnum` abgelegt worden. Ein
gleichverteilter `base64url`-String der Länge 24 enthält keines von beiden mit 47 %
Wahrscheinlichkeit. Gemessen in der ersten Fassung:
- 47 % der `base64url`-Köder ließen sich aussortieren,
- 13 % der `alnum`-Köder (Länge 12),
- 12 % der `dte`-Köder, die die Erkennung als „zufällig“ einstufen würde.

Das ist kein Schlüsseltest, aber ein Filter, der um einen konstanten Faktor hilft.

**`ConditionedDte` schließt das exakt.** Sei $P$ das öffentliche Prädikat, das jedes echte
Secret mit diesen Metadaten erfüllt:
- `uniform`: kleinstes Alphabet $= A$ und Erkennung $=$ gespeichertes Ergebnis.
- `dte`: Erkennung $=$ gespeichertes Ergebnis.

Der Seed besteht aus $t$ Blöcken des inneren Kodierers.
- **Decode** gibt das erste Block-Ergebnis zurück, das $P$ erfüllt.
- **Encode** simuliert genau das. Es zieht Zufallsblöcke, bis einer $P$ erfüllt, setzt an
  dessen Stelle die Kodierung des echten Secrets und füllt den Rest zufällig auf.

*Lemma.* Unter einem gleichverteilten Seed ist die Ausgabe des Decoders verteilt wie die
innere Köderverteilung, bedingt auf $P$. Für ein Secret aus dieser bedingten Verteilung
ist der Seed des Encoders genauso verteilt wie ein gleichverteilter Seed. Beides gilt bis
auf $(1-a)^t$, wobei $a$ die Akzeptanzrate ist.

*Beweis.*
- **Decode:** Die Blöcke eines gleichverteilten Seeds sind unabhängig. Die Ausgabe ist
  der erste akzeptierte Block. Bedingt auf mindestens einen akzeptierten Block ist das
  eine Ziehung aus der Köderverteilung, bedingt auf $P$.
- **Encode:**
  - Die Blöcke vor der Position $j$ sind unabhängige, verworfene Zufallsblöcke.
  - Die Position $j$ ist wie beim Decoder geometrisch verteilt.
  - Block $j$ ist ein Seed des Secrets. Bei einem Secret aus der bedingten Verteilung
    ist das ein gleichverteilter, akzeptierter Block (innere Kodierer wie oben).
  - Die Blöcke danach sind gleichverteilt.

Daraus folgt dieselbe gemeinsame Verteilung. $\square$

$t$ wird bei jedem Speichern aus einer gemessenen unteren Schranke für $a$ gewählt
(1024 Stichproben, drei Standardabweichungen), sodass $(1-a)^t < 2^{-40}$ gilt. $t$
ergibt sich aus der Seed-Länge. Diese hängt also nur von den öffentlichen Metadaten und
vom Messrauschen ab, nicht vom Secret. Mit $P$ lassen sich jetzt keine Köder mehr
aussortieren. Im Test waren 300 von 300 Ködern je Fall konsistent.

**Kosten:** Der Seed wird länger. Typisch sind 17–30 Blöcke, etwa 0,3–3 KB pro Eintrag.
Bei einer Umschaltung gegen die Erkennung sind es bis zu 40 KB, weil dann wenige Köder
akzeptiert werden.

**Was bleibt:**
- Wird die Erkennung überstimmt, stimmt die Modellannahme für dieses eine Secret
  womöglich nicht: Ein als „zufällig“ markiertes Menschenpasswort bleibt unter
  Zufalls-Ködern erkennbar. Das gilt auch für menschliche Passwörter über 64 Zeichen.
- Für `dte`-Einträge gilt weiter T4. Der Schutz ist nur so gut, wie `PasswordDte` echte
  Menschenpasswörter modelliert.
- `SecretShape.LooksRandom` ist jetzt Teil des Dateiformats. Ändert man die Funktion,
  dekodieren bestehende Einträge anders. Änderungen brauchen deshalb eine neue Version.

**Metadaten pro Eintrag:**
- `encoding` = `plain`, `dte` oder `uniform`,
- `shape` = `random` oder `human`,
- bei `uniform` zusätzlich `alphabet` und `length`.

Keines davon ist ein Schlüsseltest. Alle sind unter jedem Kandidaten gleich, und die
Köder erfüllen sie.

**Geprüft:** siehe Abschnitt 11.4.

### 11.2 Tresordatei (`*.qpv`)

Quantum Pass speichert den Tresor jetzt in einer XML-Datei (`Vault.cs`). Jede Änderung
wird sofort geschrieben. Das Schreiben ist atomar: Die neue Datei ersetzt die alte, und
die vorherige Version bleibt als `*.qpv.bak` erhalten.

| Inhalt | Speicherung | Grund |
|---|---|---|
| Passwörter | RW7-Envelope (RW6 wird gelesen) plus `encoding`, `shape` und bei `uniform` auch `alphabet`, `length` | wie in Abschnitt 11. Format-Version 2; Version-1-Dateien (`dte`-Flag) werden weiter gelesen. |
| Kategorien, Titel, Benutzernamen, Notizen | **Klartext** | Mit dem Master-Passwort verschlüsselt wären sie ein Schlüsseltest: „Gmail“ wird nur unter dem richtigen Kandidaten lesbar. Entscheidung des Eigentümers. |
| Prüfsumme, MAC, Passwort-Verifier | **keine** | Jedes davon gelänge nur unter dem richtigen Master-Passwort. |

Folgen dieser Entscheidung:
- Wer die Datei hat, sieht, bei welchen Diensten Konten bestehen und unter welchem
  Benutzernamen.
- Er kann damit das Master-Passwort aber nicht erkennen. Die Garantien aus T2 und T4
  bleiben vollständig erhalten.
- Ein falsch eingetipptes Master-Passwort beim Öffnen wird nicht erkannt. Deshalb
  verlangt Quantum Pass beim Anlegen eines Tresors die doppelte Eingabe.

### 11.3 Passwörter im Arbeitsspeicher, Zufallsquelle

**Kein Passwort als String.** .NET-Strings sind unveränderlich, der GC nullt nicht, was
er einsammelt, und beim Verdichten kann eine alte Kopie liegen bleiben. Ein Passwort, das
einmal ein String war, lässt sich nicht mehr löschen. Deshalb gilt jetzt:

| Stelle | Vorher | Jetzt |
|---|---|---|
| Eingabefelder (Eintrag, Master-Passwort) | WinForms-`TextBox`: `Text` ist ein String, das native Edit-Control hält eine Klartextkopie | `MetroSecureField`: Inhalt in einem `SecureString` (per DPAPI verschlüsselt), Eingabe Zeichen für Zeichen; Zeichnen per GDI direkt aus einem unverwalteten Puffer, der sofort genullt wird. Eine Festbreitenschrift (Consolas), damit Breiten und Cursorposition nichts über die Zeichen verraten. |
| Zwischen den Schritten | Strings (`revealedPassword`, `pendingGenerated`, `copiedText`) | `char[]` aus `SecretMemory`: ab der Allokation gepinnt (der GC verschiebt sie nie, hinterlässt also keine Kopie) und nach Gebrauch genullt. Der Zustand „unverändert“ wird über Flags verfolgt statt über Textvergleiche. |
| Master-Passwort | String aus dem Dialog | `SecureString` → gepinnte Hälften nur für die Dauer einer Operation |
| Kodierer (`PasswordDte`, `UniformDte`, `ConditionedDte`, `SecretShape`) | Strings, `BigInteger` (nicht löschbar) | `char[]`-API; eigene `uint[]`-Arithmetik in gepinnten Puffern statt `BigInteger` |
| Kern (`CRincewind`) | Klartext als String; Keystream in statischen Feldern | `encryptString(char[]…)`, `decryptChars(…)`; Keystream gepinnt und gelöscht (§9.5) |
| Zwischenablage | WinForms-`Clipboard` (nur Strings); Löschen nach Textvergleich | Win32-API direkt aus dem gelöschten Puffer, mit den Opt-out-Formaten für Verlauf, Cloud und Monitore; Löschen nur, wenn die Sequenznummer unverändert ist (ohne die Zwischenablage zurückzulesen) |
| Passwortgenerator | String | OS-CSPRNG direkt in gepinnte Puffer, Rejection Sampling auf 95 Zeichen |

Die String-Overloads der Bibliothek bleiben aus Kompatibilitätsgründen bestehen und sind
mit „NOT FOR SECRETS“ markiert. Quantum Pass verwendet sie nicht mehr für Passwörter.

*Was bleibt:*
- Der Argon2id-Schlüssel (`master`) und die HMAC-Teilschlüssel liegen in normalen,
  ungepinnten Byte-Arrays (Konscious gibt sie so zurück). Sie werden gelöscht, können
  aber vorher vom GC kopiert worden sein. Das sind abgeleitete Schlüssel, keine
  Passwörter.
- Ein RNG-Plugin gibt sein eigenes, ungepinntes Byte-Array zurück. Es wird sofort
  gelöscht.
- Was Windows selbst tut, liegt außerhalb der Anwendung: Zwischenablage (sobald kopiert),
  Auslagerungsdatei, Ruhezustand, Speicherabbilder.

**Zufallsquelle.** Standard ist der OS-CSPRNG (§9.4). Unter *Settings* stehen zur Wahl:
- Hardware-RNG an einem seriellen Port (Port, Baudrate),
- Quanten-RNG über den LFDR-Webdienst (URL mit `{num}`, nur `https://`).

Die Einstellungen liegen in `%APPDATA%\Quantum Pass\settings.xml` und enthalten nichts
Geheimes. Die Plugins erhalten sie über Umgebungsvariablen des eigenen Prozesses. Eine
neue Quelle wird vor dem Speichern einmal ausprobiert. Fällt die gewählte Quelle später
aus, schaltet Quantum Pass nicht still auf den OS-CSPRNG um. Der Nutzer wird gefragt.

### 11.4 Build und Tests

**Build:** `dotnet build` mit dem .NET SDK 8 und dem echten Argon2id-Paket (Konscious
1.3.1), ohne Visual Studio. Er läuft ohne Fehler; die Plugins (ChaCha20, Hardware-RNG,
Quanten-RNG) landen neben der `.exe`.

**Testprojekt** `Tests/LibRincewind.Tests`: ein Konsolenprogramm ohne Test-Framework.
Start mit `Tests/run-tests.ps1`; der Exit-Code ist die Zahl der Fehlschläge. Geprüft
werden 89 Aussagen:
- Argon2id gegen den Testvektor aus RFC 9106 (Abschnitt 5.3).
- `SecretMemory`: Löschen, Kopieren, Vergleich.
- RW7: Round-Trip, falsches Passwort ohne Fehler, frische Salze und IVs, die behobene
  `0x1F`-Kollision.
- RW6: Ein Legacy-Envelope wird mit der `0x1F`-Verknüpfung gelesen. Er wird aus einem
  RW7-Envelope mit identischer Argon2id-Eingabe gebaut. Tag und KdfParams, die nicht
  zusammenpassen, werden abgelehnt.
- Parsing: RW5, Müll, feindliche Speicherkosten, Nicht-ASCII.
- Regressionsvektoren: ein fest eingetragener RW7-Envelope und zehn feste
  Dekodierungen von `PasswordDte`, `UniformDte` und `ConditionedDte`. Ändert sich der
  Schlüsselplan oder ein Dekoder, schlagen sie fehl. Bestehende Tresore würden dann
  ebenfalls unlesbar.
- `UniformDte`: Round-Trip für alle 11 Alphabete, Länge 1–64; Gleichverteilung per
  χ²-Test.
- `PasswordDte`: Round-Trip, Totalität auf 2000 Zufalls-Seeds.
- `SecretShape`: 13 feste Urteile.
- `ConditionedDte`: 7 Fälle, je 200 Köder gegen die öffentlichen Metadaten.
- Tresorformat v2 und v1, unbekannte Kodierung, fremdes XML.
- `VaultCrypto`: Köder unter 12 falschen Master-Passwörtern, Gleichverteilung des
  Generators (χ²).
- Settings: Round-Trip, beschädigte Datei, eine ausgefallene Quelle wirft statt still
  umzuschalten.

Zusätzlich prüft ein UI-Harness 62 Aussagen über die Oberfläche: das sichere Feld, Kopieren
und Löschen der Zwischenablage, keine String-Felder in `Form1` und `VaultCrypto`, den
Settings-Dialog.

*Einschränkung auf dem Build-Rechner:* Die Windows-Anwendungssteuerung lädt dort keine
frisch gebauten, unsignierten DLLs. `run-tests.ps1` erkennt das und kompiliert die
Quellen dann im Speicher (mit dem echten Argon2id-Paket). Das ChaCha20-Plugin muss von
der Platte geladen werden und bleibt dort blockiert. Die beiden ChaCha20-Prüfungen
erscheinen deshalb als SKIP, und für ChaCha20 ist noch kein Regressionsvektor
eingetragen (`run-tests.ps1 -Golden` auf einem Rechner ohne diese Sperre erzeugt ihn).

### Literatur
* C. E. Shannon, *Communication Theory of Secrecy Systems*, 1949.
* A. Juels, T. Ristenpart, *Honey Encryption: Security Beyond the Brute-Force Bound*, EUROCRYPT 2014.
* R. Chatterjee et al., *Cracking-Resistant Password Vaults using Natural Language Encoders*, IEEE S&P 2015.
* M. Golla et al., *On the Security of Cracking-Resistant Password Vaults*, ACM CCS 2016.
* L. K. Grover, *A fast quantum mechanical algorithm for database search*, STOC 1996.
