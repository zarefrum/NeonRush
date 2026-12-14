// Neon Rush — простой установщик. Игра лежит внутри exe как ресурс game.zip.
using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class Setup : Form
{
    TextBox pathBox; Button browse, install; ProgressBar bar; Label status;
    CheckBox shortcut, launch;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new Setup());
    }

    Setup()
    {
        Text = "Установка Neon Rush";
        ClientSize = new Size(520, 300);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 16, 30); ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var title = new Label { Text = "NEON RUSH", Font = new Font("Bahnschrift", 26f, FontStyle.Bold),
            ForeColor = Color.FromArgb(255, 90, 200), AutoSize = true, Location = new Point(20, 14) };
        var sub = new Label { Text = "Аркадная гонка по ночному городу", ForeColor = Color.FromArgb(170, 170, 200),
            AutoSize = true, Location = new Point(24, 60) };
        var where = new Label { Text = "Куда установить:", AutoSize = true, Location = new Point(20, 100) };

        pathBox = new TextBox { Location = new Point(20, 124), Width = 390,
            Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Neon Rush") };
        browse = new Button { Text = "Обзор…", Location = new Point(420, 122), Width = 80, FlatStyle = FlatStyle.Flat };
        browse.Click += delegate {
            using (var d = new FolderBrowserDialog())
                if (d.ShowDialog() == DialogResult.OK) pathBox.Text = Path.Combine(d.SelectedPath, "Neon Rush");
        };

        shortcut = new CheckBox { Text = "Ярлык на рабочем столе", Checked = true, AutoSize = true, Location = new Point(20, 160) };
        launch = new CheckBox { Text = "Запустить после установки", Checked = true, AutoSize = true, Location = new Point(20, 186) };

        bar = new ProgressBar { Location = new Point(20, 222), Width = 480, Height = 18 };
        status = new Label { Text = "Нужно ~220 МБ на диске.", ForeColor = Color.FromArgb(170, 170, 200),
            AutoSize = true, Location = new Point(20, 248) };

        install = new Button { Text = "Установить", Location = new Point(380, 252), Size = new Size(120, 34),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(200, 50, 150) };
        install.Click += delegate { Start(); };

        Controls.AddRange(new Control[] { title, sub, where, pathBox, browse, shortcut, launch, bar, status, install });
    }

    void Start()
    {
        string dir = pathBox.Text.Trim();
        if (dir.Length == 0) return;
        install.Enabled = browse.Enabled = pathBox.Enabled = false;
        bool mkLink = shortcut.Checked, run = launch.Checked;
        var t = new Thread(() => Work(dir, mkLink, run)); t.IsBackground = true; t.Start();
    }

    void Ui(Action a) { BeginInvoke(a); }

    void Work(string dir, bool mkLink, bool run)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("game.zip"))
            using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                int total = zip.Entries.Count, i = 0;
                string root = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
                foreach (var e in zip.Entries)
                {
                    string dest = Path.GetFullPath(Path.Combine(dir, e.FullName));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    if (e.FullName.EndsWith("/")) Directory.CreateDirectory(dest);
                    else { Directory.CreateDirectory(Path.GetDirectoryName(dest)); e.ExtractToFile(dest, true); }
                    i++;
                    int p = i * 100 / total; string n = e.Name;
                    Ui(() => { bar.Value = p; status.Text = "Копирую: " + n; });
                }
            }
            string exe = Path.Combine(dir, "NeonRush.exe");
            if (mkLink) MakeShortcut(exe, dir);
            Ui(() => {
                bar.Value = 100; status.Text = "Готово! Игра установлена.";
                install.Text = "Закрыть"; install.Enabled = true;
                install.Click += delegate { Close(); };
                if (run) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { WorkingDirectory = dir });
            });
        }
        catch (Exception ex)
        {
            Ui(() => {
                MessageBox.Show(this, "Не получилось установить:\n" + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                install.Enabled = browse.Enabled = pathBox.Enabled = true; status.Text = "Ошибка, попробуй другую папку.";
            });
        }
    }

    static void MakeShortcut(string exe, string dir)
    {
        try
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Neon Rush.lnk");
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            var st = sc.GetType();
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exe });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { dir });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { exe + ",0" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }
        catch { }
    }
}
