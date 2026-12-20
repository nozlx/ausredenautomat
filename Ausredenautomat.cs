// Ausredenautomat – für jede Lebenslage die passende Ausrede. Auf Wunsch auch vorgelesen.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Speech.Synthesis;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        UI.Init();
        Application.Run(new Machine());
    }
}

static class Excuses
{
    public static readonly string[] Categories = { "Zu spät", "Hausaufgaben", "Nicht geantwortet", "Absagen", "Nicht aufgeräumt" };

    static readonly string[][] Openers =
    {
        new[] { "Sorry, dass ich zu spät bin, aber", "Ich wäre pünktlich gewesen, aber", "Ich war eigentlich schon fast da, aber", "Bevor du was sagst:", "Du wirst es nicht glauben, aber" },
        new[] { "Ich hab die Hausaufgaben gemacht, wirklich, aber", "Die Hausaufgaben sind leider weg, denn", "Ich wollte gerade anfangen, aber", "Ich hatte sie schon fast fertig, aber" },
        new[] { "Sorry, dass ich nicht geantwortet hab, aber", "Ich hab deine Nachricht gesehen, aber", "Ich wollte dir gerade schreiben, aber", "Ich schwöre, ich hab geantwortet, aber" },
        new[] { "Ich kann heute leider nicht kommen, denn", "Ich muss leider absagen, denn", "Ich würde echt gerne kommen, aber", "Ich hatte mich so gefreut, aber" },
        new[] { "Ich wollte aufräumen, ehrlich, aber", "Das Zimmer sieht so aus, denn", "Ich hab schon angefangen aufzuräumen, aber", "Das ist kein Chaos, das ist ein System, denn" },
    };

    static readonly string[] SubjectsNormal = { "mein Bus", "meine Mutter", "mein Handy", "der Nachbar", "mein kleiner Bruder", "die Bahn", "mein Wecker", "mein Hund", "mein Laptop", "die Katze" };
    static readonly string[] SubjectsWild =
    {
        "ein Waschbär", "eine Horde Tauben", "mein Toaster", "ein verwirrter Pinguin", "ein Typ im Dinokostüm", "meine Oma auf dem E-Scooter",
        "ein sprechender Kühlschrank", "ein Influencer mit Ringlicht", "ein Eichhörnchen mit Sonnenbrille", "eine Gruppe Rentner beim Flashmob", "mein Spiegelbild", "ein Alpaka"
    };

    static readonly string[] ActionsNormal =
    {
        "ist einfach nicht gekommen", "hat sich komplett aufgehängt", "hat mich zugeparkt", "hat plötzlich ein Update gemacht",
        "hat meinen Schlüssel versteckt", "hat mich ewig vollgequatscht", "war auf einmal spurlos verschwunden", "hat den ganzen Flur blockiert"
    };
    static readonly string[] ActionsWild =
    {
        "hat meine Schuhe als Nest benutzt", "hat heimlich das WLAN-Passwort geändert", "hat mich zu einem Tanzbattle herausgefordert",
        "hat meinen Rucksack entführt", "hat die Haustür von außen mit Klebeband verziert", "hat steif und fest behauptet, heute sei Sonntag",
        "hat mir beide Socken geklaut", "hat mich in ein Gespräch über Steuern verwickelt", "hat sich vor die Tür gelegt und wollte nicht weg",
        "hat Glitzer über einfach alles gekippt", "hat meine Stimme imitiert und alle Termine abgesagt", "hat mich für einen Promi gehalten"
    };

    static readonly string[] EndsNormal =
    {
        "und dann musste ich alles noch mal von vorne machen.", "und ich musste das erst mal klären.", "und danach war mein Akku bei 1 %.",
        "und ich hab natürlich den nächsten Bus verpasst.", "und das hat ewig gedauert.", "und ich wusste echt nicht, was ich machen soll."
    };
    static readonly string[] EndsWild =
    {
        "und ich musste ihn mit Möhren rauslocken.", "und jetzt bin ich offiziell Ehrenmitglied einer Tauben-Gang.", "und ich hab verloren. Knapp.",
        "und die Polizei hat nur gelacht.", "und seitdem riecht alles nach Zimt.", "und ich musste einen Vertrag unterschreiben, den ich nicht verstehe.",
        "und ich durfte erst nach drei Runden Uno gehen.", "und jetzt hab ich ein Haustier, glaube ich.", "und irgendwie bin ich jetzt im Fernsehen.",
        "und ich hab dabei aus Versehen Französisch gelernt."
    };

    public static readonly string[] Levels = { "Harmlos", "Frech", "Dreist", "Völlig absurd" };

    public static string Make(Random r, int category, int level, out int wild)
    {
        double p = level / 3.0;
        wild = 0;
        bool w1 = r.NextDouble() < p, w2 = r.NextDouble() < p, w3 = r.NextDouble() < p;
        if (level == 3) w1 = w2 = w3 = true;
        if (w1) wild++; if (w2) wild++; if (w3) wild++;
        string[] op = Openers[category];
        string subj = w1 ? Pick(r, SubjectsWild) : Pick(r, SubjectsNormal);
        string act = w2 ? Pick(r, ActionsWild) : Pick(r, ActionsNormal);
        string end = w3 ? Pick(r, EndsWild) : Pick(r, EndsNormal);
        string opener = Pick(r, op);
        if (opener.EndsWith(":")) subj = char.ToUpper(subj[0]) + subj.Substring(1);
        return opener + " " + subj + " " + act + ", " + end;
    }

    static string Pick(Random r, string[] a) { return a[r.Next(a.Length)]; }
}

class Machine : Form
{
    readonly Random R = new Random();
    readonly Btn[] cats = new Btn[5], levels = new Btn[4];
    readonly Btn next = new Btn("Neue Ausrede"), speak = new Btn("Vorlesen"), copy = new Btn("Kopieren");
    readonly Timer anim = new Timer { Interval = 16 };
    SpeechSynthesizer voice;
    int category, level = 1, wild, credibility;
    string text = "", shown = "";
    float meter, meterTarget;
    string toast; int toastTicks;

    public Machine()
    {
        Text = "Ausredenautomat";
        Icon = UI.AppIcon();
        BackColor = UI.Bg;
        ClientSize = new Size(UI.P(720), UI.P(560));
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        KeyPreview = true;

        int x = UI.P(24);
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            Btn b = new Btn(Excuses.Categories[i]) { Font = UI.F(9.5f, true) };
            using (Graphics g = CreateGraphics()) b.Size = new Size((int)g.MeasureString(b.Text, b.Font).Width + UI.P(28), UI.P(36));
            b.Location = new Point(x, UI.P(92));
            x += b.Width + UI.P(8);
            b.Click += delegate { category = idx; Generate(); };
            cats[i] = b; Controls.Add(b);
        }
        x = UI.P(24);
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            Btn b = new Btn(Excuses.Levels[i]) { Font = UI.F(9.5f, true), Size = new Size(UI.P(124), UI.P(34)) };
            b.Location = new Point(UI.P(150) + i * UI.P(132), UI.P(146));
            b.Click += delegate { level = idx; Generate(); };
            levels[i] = b; Controls.Add(b);
        }
        next.Accent = Color.FromArgb(255, 145, 77);
        next.Size = new Size(UI.P(260), UI.P(52));
        next.Font = UI.F(12, true);
        next.Location = new Point(UI.P(24), UI.P(484));
        speak.Size = copy.Size = new Size(UI.P(200), UI.P(52));
        speak.Location = new Point(UI.P(296), UI.P(484));
        copy.Location = new Point(UI.P(508), UI.P(484));
        next.Click += delegate { Generate(); };
        speak.Click += delegate { Speak(); };
        copy.Click += delegate { try { Clipboard.SetText(text); Toast("Kopiert. Viel Glück!"); } catch { } };
        Controls.AddRange(new Control[] { next, speak, copy });

        anim.Tick += delegate { Animate(); };
        anim.Start();
        Generate();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UI.Dark(this); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Generate(); e.Handled = true; e.SuppressKeyPress = true; }
        else if (e.KeyCode == Keys.V) Speak();
        base.OnKeyDown(e);
    }

    // Leertaste soll nicht den gerade fokussierten Knopf drücken.
    protected override bool ProcessDialogKey(Keys k)
    {
        if (k == Keys.Space || k == Keys.Enter) { Generate(); return true; }
        return base.ProcessDialogKey(k);
    }

    void Generate()
    {
        text = Excuses.Make(R, category, level, out wild);
        shown = "";
        int[] baseCred = { 88, 55, 22, 3 };
        credibility = Math.Max(1, Math.Min(97, baseCred[wild] + R.Next(-8, 9)));
        meterTarget = credibility / 100f;
        for (int i = 0; i < 5; i++) cats[i].Accent = i == category ? Color.FromArgb(108, 92, 231) : Color.Empty;
        for (int i = 0; i < 4; i++) levels[i].Accent = i == level ? Color.FromArgb(232, 67, 147) : Color.Empty;
        Invalidate(true);
    }

    void Animate()
    {
        bool dirty = false;
        if (shown.Length < text.Length) { shown = text.Substring(0, Math.Min(text.Length, shown.Length + 3)); dirty = true; }
        if (Math.Abs(meter - meterTarget) > 0.002f) { meter += (meterTarget - meter) * 0.12f; dirty = true; }
        if (toastTicks > 0 && --toastTicks == 0) { toast = null; dirty = true; }
        if (dirty) Invalidate();
    }

    void Toast(string s) { toast = s; toastTicks = 120; Invalidate(); }

    void Speak()
    {
        if (UI.Test) return;
        try
        {
            if (voice == null)
            {
                voice = new SpeechSynthesizer();
                InstalledVoice de = voice.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "de");
                if (de != null) voice.SelectVoice(de.VoiceInfo.Name);
                voice.Rate = 1;
            }
            voice.SpeakAsyncCancelAll();
            voice.SpeakAsync(text);
        }
        catch { Toast("Auf diesem PC ist keine Sprachausgabe installiert."); }
    }

    static string Verdict(int c)
    {
        if (c >= 75) return "Klingt echt. Das könnte klappen.";
        if (c >= 45) return "Mit ernstem Gesicht vortragen.";
        if (c >= 15) return "Funktioniert höchstens bei Oma.";
        return "Glaubt dir niemand. Aber Respekt für den Mut.";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; UI.Hq(g);
        float u = UI.S;
        int w = ClientSize.Width;
        using (LinearGradientBrush bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(26, 30, 50), UI.Bg, 90f)) g.FillRectangle(bg, ClientRectangle);
        using (Font f = UI.F(21, true)) using (SolidBrush b = new SolidBrush(UI.Text)) g.DrawString("Ausredenautomat", f, b, 20 * u, 18 * u);
        using (Font f = UI.F(10.5f, false)) using (SolidBrush b = new SolidBrush(UI.Dim))
        {
            g.DrawString("Wähle die Lage, dann drück die Leertaste.", f, b, 23 * u, 60 * u);
            g.DrawString("Wie dreist?", f, b, 23 * u, 153 * u);
        }

        RectangleF card = new RectangleF(24 * u, 200 * u, w - 48 * u, 200 * u);
        using (GraphicsPath p = UI.Round(card, 20 * u))
        {
            using (LinearGradientBrush cb = new LinearGradientBrush(card, Color.FromArgb(48, 46, 78), Color.FromArgb(34, 34, 52), 90f)) g.FillPath(cb, p);
            using (Pen pen = new Pen(Color.FromArgb(80, 255, 255, 255), 1.2f * u)) g.DrawPath(pen, p);
        }
        using (Font q = new Font("Georgia", 48, FontStyle.Bold)) using (SolidBrush qb = new SolidBrush(Color.FromArgb(70, 255, 145, 77)))
            g.DrawString("\u201E", q, qb, card.X + 10 * u, card.Y - 34 * u);
        using (Font f = UI.F(15, true))
            UI.Centered(g, shown, f, UI.Text, new RectangleF(card.X + 34 * u, card.Y + 16 * u, card.Width - 68 * u, card.Height - 32 * u));

        // Glaubwürdigkeit
        float my = 418 * u;
        using (Font f = UI.F(9.5f, true)) using (SolidBrush b = new SolidBrush(UI.Dim))
            g.DrawString("GLAUBWÜRDIGKEIT  " + (int)Math.Round(meter * 100) + " %", f, b, 24 * u, my);
        using (Font f = UI.F(9.5f, false)) using (SolidBrush b = new SolidBrush(UI.Text))
        {
            string v = Verdict(credibility);
            SizeF vs = g.MeasureString(v, f);
            g.DrawString(v, f, b, w - 24 * u - vs.Width, my);
        }
        RectangleF track = new RectangleF(24 * u, my + 26 * u, w - 48 * u, 12 * u);
        using (GraphicsPath tp = UI.Round(track, 6 * u)) using (SolidBrush tb = new SolidBrush(UI.Card2)) g.FillPath(tb, tp);
        if (meter > 0.01f)
        {
            RectangleF fill = new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * meter), track.Height);
            Color c = UI.Mix(Color.FromArgb(235, 77, 75), Color.FromArgb(46, 196, 120), meter);
            using (GraphicsPath fp = UI.Round(fill, 6 * u)) using (SolidBrush fb = new SolidBrush(c)) g.FillPath(fb, fp);
        }
        if (toast != null)
            using (Font f = UI.F(10, true)) UI.Centered(g, toast, f, Color.FromArgb(46, 196, 120), new RectangleF(0, 540 * u - 2, w, 20 * u));
    }
}
