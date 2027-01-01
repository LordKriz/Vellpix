using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Reflection;

// Final desktop executable is built from this source using the README command.
[assembly: AssemblyTitle("Vellpix")]
[assembly: AssemblyProduct("Vellpix")]

class App : Form
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SystemParametersInfo(int action, int param, string path, int flags);

    const string Name_ = "Vellpix";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name_);
    static readonly string Exe = Path.Combine(Home, Name_ + ".exe");
    static readonly string Config = Path.Combine(Home, "settings.txt");
    static readonly string WallpaperBackup = Path.Combine(Home, "original-wallpaper.txt");
    static readonly string DefaultPictures = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Vellpix");
    static readonly string DefaultFavorites = Path.Combine(DefaultPictures, "Favorites");
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Vellpix.url");

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    static readonly string[] Modes = { "Every few minutes", "Every few hours", "Daily", "Weekly", "Monthly" };
    static readonly string[] Sizes = { "Auto (my screen)", "All screen sizes", "1280x720 (HD)", "1366x768 (laptop)", "1600x900 (HD+)", "1920x1080 (Full HD)",
        "2560x1440 (2K / QHD)", "2560x1080 (ultrawide)", "3440x1440 (ultrawide QHD)", "3840x2160 (4K)" };

    static readonly string[] Contents = {
        "Safe only", "Sketchy only", "Safe + Sketchy",
        "NSFW only (18+)", "Safe + NSFW (18+)", "Sketchy + NSFW (18+)",
        "Safe + Sketchy + NSFW (18+)"
    };

    static readonly string[] Sources = { "Wallhaven", "Steam game screenshots", "NASA space", "Picsum photos", "My own folder", "Favorites folder" };

    static readonly string[] Categories = { "Games", "Movies", "Anime", "Anything" };
    static readonly string[] Styles = { "Any", "IRL (real people)", "Hentai (drawn)" };
    static readonly Random wallpaperRandom = new Random();

    ComboBox source = Drop(Sources), category = Drop(Categories), style = Drop(Styles);
    Label scheduleTitle = new Label { Text = "How often should it change?" }, screenTitle = new Label { Text = "Screen size" }, sourceTitle = new Label { Text = "Pictures from" };
    Label searchLabel = new Label(), categoryLabel = new Label(), contentLabel = new Label(), styleLabel = new Label();
    Panel wallhavenBox = new Panel(), folderBox = new Panel();
    TextBox folder = new TextBox();
    Label keyLabel = new Label(), info = new Label();
    LinkLabel getKey = new LinkLabel();
    ComboBox mode = Drop(Modes), size = Drop(Sizes), content = Drop(Contents);
    TextBox apiKey = new TextBox { UseSystemPasswordChar = true };
    Panel options = new Panel();
    Label preview = new Label(), nextChange = new Label();
    NumericUpDown count = Num(1, 999), times = Num(1, 24), gap = Num(1, 23), monthly = Num(1, 28);
    DateTimePicker at = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true };
    CheckBox[] days = "Mon Tue Wed Thu Fri Sat Sun".Split(new[] { ' ' }).Select(d => new CheckBox { Text = d }).ToArray();
    TextBox game = new TextBox();
    Label status = new Label();
    Button save = new Button(), now = new Button(), remove = new Button();
    Panel tabStrip = new Panel(), settingsPage = new Panel(), galleryPage = new Panel();
    Button settingsTab = new Button(), galleryTab = new Button();
    Label downloadTitle = new Label { Text = "Download folder" }, limitTitle = new Label { Text = "Maximum downloaded pictures" };
    TextBox downloadPath = new TextBox();
    Label favoritesTitle = new Label { Text = "Saved pictures folder" };
    TextBox favoritesPath = new TextBox();
    NumericUpDown downloadLimit = Num(1, 9999);
    FlowLayoutPanel galleryGrid = new FlowLayoutPanel();
    PictureBox galleryPreview = new PictureBox();
    Button starPicture = new Button(), openDownloads = new Button(), openFavorites = new Button();
    Button browseFavorites = new Button { Text = "Browse..." };
    ToolTip folderTips = new ToolTip();
    Label galleryInfo = new Label(), galleryHeading = new Label { Text = "YOUR PICTURES" }, galleryCount = new Label();
    List<string> galleryFiles = new List<string>();
    string gallerySelectedFile;
    NotifyIcon tray = new NotifyIcon();
    System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    System.Windows.Forms.Timer countdownTimer = new System.Windows.Forms.Timer();

    // saved settings (only change when the user saves)
    Dictionary<string, string> saved = new Dictionary<string, string> {
        { "mode", "Daily" }, { "count", "30" }, { "times", "1" }, { "gap", "4" }, { "monthly", "1" },
        { "at", "09:00" }, { "days", "1000000" }, { "size", Sizes[0] }, { "game", "" },
        { "content", Contents[0] }, { "key", "" },
        { "source", Sources[0] }, { "folder", "" },
        { "category", Categories[3] }, { "style", Styles[0] },
        { "downloadFolder", DefaultPictures }, { "downloadLimit", "30" }, { "favoritesFolder", DefaultFavorites } };
    DateTime last = DateTime.MinValue, retryAt = DateTime.MinValue;
    bool busy, hidden, quitting, layoutReady;

    static ComboBox Drop(string[] items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        c.Items.AddRange(items); c.SelectedIndex = 0; return c;
    }
    static NumericUpDown Num(int min, int max) { return new NumericUpDown { Minimum = min, Maximum = max, Value = min }; }

    static bool Installed { get { return string.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase); } }

    App(bool startHidden)
    {
        hidden = startHidden;
        Text = "Vellpix";
        Font = new Font("Segoe UI", 10);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(780, 470);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimumSize = new Size(760, 600);
        StartPosition = FormStartPosition.CenterScreen;

        settingsPage.BackColor = galleryPage.BackColor = Card;
        tabStrip.BackColor = Back;
        settingsTab.Text = "Settings";
        galleryTab.Text = "Downloaded pictures";
        foreach (var b in new[] { settingsTab, galleryTab })
        {
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Font = new Font("Segoe UI Semibold", 9.5f);
            b.Cursor = Cursors.Hand; b.Height = 38;
        }
        settingsTab.Click += delegate { SelectPage(false); };
        galleryTab.Click += delegate { SelectPage(true); };
        tabStrip.Controls.AddRange(new Control[] { settingsTab, galleryTab });
        Controls.Add(settingsPage);
        Controls.Add(galleryPage);
        Controls.Add(tabStrip);
        galleryPage.Visible = false;
        SelectPage(false);

        Add(scheduleTitle, 20, 15, 360, 22);
        Add(mode, 20, 40, 360, 28);
        Add(options, 20, 76, 360, 100);
        preview.ForeColor = Color.DimGray;
        Add(preview, 20, 180, 360, 22);
        Add(nextChange, 20, 204, 360, 22);
        Add(screenTitle, 20, 230, 360, 22);
        Add(size, 20, 254, 360, 28);
        Add(downloadTitle, 20, 290, 360, 22);
        Add(downloadPath, 20, 314, 265, 28);
        var browseDownloads = new Button { Text = "Browse..." };
        Add(browseDownloads, 292, 313, 88, 30);
        Add(limitTitle, 20, 350, 245, 22);
        Add(downloadLimit, 270, 346, 110, 28);
        Add(sourceTitle, 400, 15, 360, 22);
        Add(source, 400, 40, 360, 28);

        foreach (var box in new[] { wallhavenBox, folderBox }) Add(box, 400, 76, 360, 298);
        Put(wallhavenBox, searchLabel, 0, 0, 360, 22);
        Put(wallhavenBox, game, 0, 24, 360, 28);
        categoryLabel.Text = "Category";
        Put(wallhavenBox, categoryLabel, 0, 60, 360, 22);
        Put(wallhavenBox, category, 0, 84, 360, 28);
        contentLabel.Text = "Content";
        Put(wallhavenBox, contentLabel, 0, 120, 360, 22);
        Put(wallhavenBox, content, 0, 144, 360, 28);
        styleLabel.Text = "NSFW style";
        Put(wallhavenBox, styleLabel, 0, 180, 360, 22);
        Put(wallhavenBox, style, 0, 204, 360, 28);
        keyLabel.Text = "Wallhaven API key";
        Put(wallhavenBox, keyLabel, 0, 240, 220, 22);
        getKey.Text = "Get my key"; getKey.TextAlign = ContentAlignment.TopRight;
        Put(wallhavenBox, getKey, 240, 240, 120, 22);
        Put(wallhavenBox, apiKey, 0, 264, 360, 28);

        Put(folderBox, new Label { Text = "Folder with your pictures (jpg, png, bmp)" }, 0, 0, 360, 22);
        Put(folderBox, folder, 0, 24, 265, 28);
        var browse = new Button { Text = "Browse..." };
        Put(folderBox, browse, 272, 23, 88, 30);

        info.ForeColor = Color.DimGray;
        Add(info, 400, 76, 360, 66);

        browse.Click += delegate
        {
            using (var d = new FolderBrowserDialog { SelectedPath = folder.Text })
                if (d.ShowDialog(this) == DialogResult.OK) folder.Text = d.SelectedPath;
        };
        getKey.LinkClicked += delegate { try { Process.Start("https://wallhaven.cc/settings/account"); } catch { } };
        save.Text = Installed ? "Save settings" : "Install && start";
        Add(save, 20, 386, 175, 34);
        now.Text = "Change now";
        Add(now, 205, 386, 175, 34);
        Add(status, 20, 430, 360, 22);
        remove.Text = "Uninstall"; remove.Visible = Installed;
        Add(remove, 660, 430, 100, 28);
        AcceptButton = save;

        galleryGrid.AutoScroll = true;
        galleryGrid.WrapContents = true;
        galleryGrid.FlowDirection = FlowDirection.LeftToRight;
        galleryGrid.BackColor = Back;
        galleryPreview.SizeMode = PictureBoxSizeMode.Zoom;
        galleryHeading.ForeColor = Ink;
        galleryCount.ForeColor = Muted;
        favoritesTitle.ForeColor = Ink;
        starPicture.Text = "☆ Save picture";
        starPicture.FlatStyle = FlatStyle.Flat;
        starPicture.FlatAppearance.BorderSize = 0;
        starPicture.BackColor = Violet;
        starPicture.ForeColor = Color.White;
        starPicture.Cursor = Cursors.Hand;
        openDownloads.Text = "Open downloads";
        openFavorites.Text = "Open saved";
        folderTips.SetToolTip(openDownloads, "Open the folder where Vellpix downloads pictures.");
        folderTips.SetToolTip(openFavorites, "Open the folder where saved pictures are kept.");
        galleryPage.Controls.AddRange(new Control[] { galleryGrid, galleryPreview, galleryInfo, galleryHeading, galleryCount, favoritesTitle, favoritesPath, browseFavorites, starPicture, openDownloads, openFavorites });
        starPicture.Click += delegate { ToggleFavorite(); };
        openDownloads.Click += delegate
        {
            try { Directory.CreateDirectory(downloadPath.Text.Trim()); Process.Start(downloadPath.Text.Trim()); }
            catch (Exception ex) { MessageBox.Show(this, "Could not open the downloads folder.\n" + ex.Message, Text); }
        };
        openFavorites.Click += delegate
        {
            try { Directory.CreateDirectory(favoritesPath.Text.Trim()); Process.Start(favoritesPath.Text.Trim()); }
            catch (Exception ex) { MessageBox.Show(this, "Could not open the saved pictures folder.\n" + ex.Message, Text); }
        };
        browseDownloads.Click += delegate
        {
            using (var d = new FolderBrowserDialog { SelectedPath = downloadPath.Text })
                if (d.ShowDialog(this) == DialogResult.OK) downloadPath.Text = d.SelectedPath;
        };
        browseFavorites.Click += delegate
        {
            using (var d = new FolderBrowserDialog { SelectedPath = favoritesPath.Text })
                if (d.ShowDialog(this) == DialogResult.OK) { favoritesPath.Text = d.SelectedPath; CommitFavoritesFolder(); }
        };
        favoritesPath.Validated += delegate { CommitFavoritesFolder(); };

        Load_();
        Fill();
        ShowOptions();
        ShowSource();
        content.SelectedIndexChanged += delegate { ShowSource(); };
        category.SelectedIndexChanged += delegate { ShowSource(); };
        source.SelectedIndexChanged += delegate { ShowSource(); };

        mode.SelectedIndexChanged += delegate { ShowOptions(); };
        EventHandler refresh = delegate { Preview(); };
        foreach (var n in new[] { count, times, gap, monthly }) { n.ValueChanged += refresh; n.TextChanged += refresh; }
        at.ValueChanged += refresh;
        foreach (var d in days) d.CheckedChanged += refresh;

        save.Click += delegate { Save(); };
        now.Click += delegate
        {
            if (Ready()) Change(Read());
        };
        remove.Click += delegate { Uninstall(); };

        Skin();

        if (Installed)
        {
            tray.Icon = Icon;
            tray.Text = "Vellpix";
            tray.Visible = true;
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open", null, delegate { Reveal(); });
            menu.Items.Add("Change now", null, delegate { ChangeSaved(); });
            menu.Items.Add("Exit", null, delegate { quitting = true; Close(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { Reveal(); };
            timer.Interval = 15000;
            timer.Tick += delegate { Check(); UpdateNextChange(); };
            timer.Start();
            countdownTimer.Interval = 1000;
            countdownTimer.Tick += delegate { UpdateNextChange(); };
            countdownTimer.Start();
        }
        layoutReady = true;
        LayoutResponsive();
        if (Installed) { Check(); UpdateNextChange(); }
    }

    // ---------- look ----------
    static readonly Color Back = Color.FromArgb(13, 15, 28), Card = Color.FromArgb(25, 28, 48), Field = Color.FromArgb(38, 42, 68),
        Ink = Color.FromArgb(236, 238, 250), Muted = Color.FromArgb(150, 156, 188), Violet = Color.FromArgb(124, 92, 255), Cyan = Color.FromArgb(56, 214, 236);
    float zoom = 1;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }   // dark title bar
    }

    void Glyph(Label l, string glyph)
    {
        l.Padding = new Padding((int)(24 * zoom), 0, 0, 0);
        l.Paint += (o, e) =>
        {
            using (var f = new Font("Segoe MDL2 Assets", 11))
                TextRenderer.DrawText(e.Graphics, glyph, f, new Point(0, (int)(2 * zoom)), Cyan, TextFormatFlags.NoPadding);
        };
    }

    void Paint_(Button b, string glyph, Color fill)
    {
        b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
        b.BackColor = fill; b.ForeColor = Color.White; b.Cursor = Cursors.Hand;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(fill, 0.2f);
        b.Paint += (o, e) =>
        {
            using (var f = new Font("Segoe MDL2 Assets", 11))
                TextRenderer.DrawText(e.Graphics, glyph, f, new Point((int)(12 * zoom), (b.Height - (int)(16 * zoom)) / 2), b.Enabled ? Color.White : Muted, TextFormatFlags.NoPadding);
        };
    }

    void Style(Control c)
    {
        var combo = c as ComboBox;
        if (combo != null) combo.FlatStyle = FlatStyle.Flat;
        if (c is ComboBox || c is TextBox || c is NumericUpDown) { c.BackColor = Field; c.ForeColor = Ink; }
        if (c is TextBox) ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
        if (c is CheckBox) { c.ForeColor = Ink; c.BackColor = Card; }
    }

    void StyleAll(Control root)
    {
        foreach (Control c in root.Controls)
        {
            Style(c);
            if (c is Label || c is Panel) c.BackColor = Card;
            if (c.Text == "How often should it change?") Glyph((Label)c, "\uE823");
            else if (c.Text == "Screen size") Glyph((Label)c, "\uE7F4");
            else if (c.Text == "Pictures from") Glyph((Label)c, "\uEB9F");
            else if (c.Text.StartsWith("Folder with")) Glyph((Label)c, "\uE8B7");
            else if (c.Text.StartsWith("Link that")) Glyph((Label)c, "\uE71B");
            if (c is Panel) StyleAll(c);
        }
    }

    void Skin()
    {
        zoom = ClientSize.Width / 780f;
        ClientSize = new Size((int)(820 * zoom), (int)(566 * zoom));
        BackColor = Back; ForeColor = Ink; DoubleBuffered = true;

        StyleAll(this);
        settingsPage.BackColor = galleryPage.BackColor = Card;
        StyleAll(settingsPage);
        StyleAll(galleryPage);
        foreach (var c in new Control[] { count, times, gap, monthly, at }) Style(c);
        foreach (var d in days) Style(d);
        Glyph(searchLabel, "\uE721"); Glyph(categoryLabel, "\uE8EC"); Glyph(contentLabel, "\uEA18");
        Glyph(styleLabel, "\uE790"); Glyph(keyLabel, "\uE8D7"); Glyph(preview, "\uE946"); Glyph(nextChange, "\uE823"); Glyph(info, "\uE946");
        preview.ForeColor = nextChange.ForeColor = info.ForeColor = Muted;
        status.BackColor = Color.Transparent; status.ForeColor = Cyan;
        remove.BackColor = Back;
        getKey.LinkColor = Cyan;
        Paint_(save, "\uE74E", Violet);
        Paint_(now, "\uE72C", Field);
        Paint_(remove, "\uE74D", Color.FromArgb(120, 40, 62));
        Paint_(openDownloads, "", Field);
        Paint_(openFavorites, "", Field);
        foreach (var browseButton in settingsPage.Controls.OfType<Button>().Where(b => b.Text == "Browse...")) Paint_(browseButton, "", Field);
        Paint_(browseFavorites, "", Field);
        foreach (Control c in wallhavenBox.Parent.Controls) if (c == folderBox) foreach (Control b in c.Controls) if (b is Button) Paint_((Button)b, "", Field);

        using (var logo = new Bitmap(64, 64))
        {
            using (var g = Graphics.FromImage(logo)) Logo(g, new Rectangle(0, 0, 64, 64));
            Icon = Icon.FromHandle(logo.GetHicon());
        }
    }

    Rectangle ResponsiveBounds(float x, float y, float width, float height)
    {
        return new Rectangle((int)Math.Round(x * zoom), (int)Math.Round(y * zoom),
            Math.Max(1, (int)Math.Round(width * zoom)), Math.Max(1, (int)Math.Round(height * zoom)));
    }

    void LayoutResponsive()
    {
        if (!layoutReady || zoom <= 0) return;
        float width = ClientSize.Width / zoom, height = ClientSize.Height / zoom;
        float colWidth = Math.Max(300, (width - 42) / 2f);
        float leftX = 14, rightX = leftX + colWidth + 16, inner = colWidth - 28;
        Func<float, float, float, float, Rectangle> pageBounds = (x, y, w, h) => ResponsiveBounds(x, y - 104, w, h);
        tabStrip.Bounds = ResponsiveBounds(12, 82, width - 24, 38);
        settingsTab.Bounds = ResponsiveBounds(0, 0, 154, 38);
        galleryTab.Bounds = ResponsiveBounds(154, 0, 190, 38);
        settingsPage.Bounds = galleryPage.Bounds = ResponsiveBounds(12, 120, width - 24, height - 130);
        float pageHeight = settingsPage.ClientSize.Height / zoom;
        float footerButtonY = pageHeight - 60;
        scheduleTitle.Bounds = pageBounds(leftX + 14, 107, inner, 22);
        mode.Bounds = pageBounds(leftX + 14, 132, inner, 28);
        options.Bounds = pageBounds(leftX + 14, 168, inner, 100);
        preview.Bounds = pageBounds(leftX + 14, 272, inner, 22);
        nextChange.Bounds = pageBounds(leftX + 14, 296, inner, 22);
        screenTitle.Bounds = pageBounds(leftX + 14, 322, inner, 22);
        size.Bounds = pageBounds(leftX + 14, 346, inner, 28);
        downloadTitle.Bounds = pageBounds(leftX + 14, 382, inner, 22);
        downloadPath.Bounds = pageBounds(leftX + 14, 406, inner - 96, 28);
        var browseDownloads = settingsPage.Controls.OfType<Button>().FirstOrDefault(b => b.Text == "Browse...");
        if (browseDownloads != null) browseDownloads.Bounds = pageBounds(leftX + inner - 74, 405, 88, 30);
        limitTitle.Bounds = pageBounds(leftX + 14, 442, inner - 120, 22);
        downloadLimit.Bounds = pageBounds(leftX + inner - 94, 438, 108, 28);

        sourceTitle.Bounds = pageBounds(rightX + 14, 107, inner, 22);
        source.Bounds = pageBounds(rightX + 14, 132, inner, 28);
        wallhavenBox.Bounds = pageBounds(rightX + 14, 168, inner, 298);
        folderBox.Bounds = wallhavenBox.Bounds;
        info.Bounds = pageBounds(rightX + 14, 168, inner, 66);

        searchLabel.Width = categoryLabel.Width = contentLabel.Width = styleLabel.Width = apiKey.Width = (int)Math.Round(inner * zoom);
        game.Width = category.Width = content.Width = style.Width = (int)Math.Round(inner * zoom);
        getKey.Left = (int)Math.Round((inner - 120) * zoom);
        foreach (var c in new Control[] { searchLabel, game, categoryLabel, category, contentLabel, content, styleLabel, style, keyLabel, apiKey })
            if (c.Parent == wallhavenBox) c.Left = 0;
        keyLabel.Width = (int)Math.Round((inner - 140) * zoom);
        getKey.Width = (int)Math.Round(120 * zoom);
        folder.Width = (int)Math.Round((inner - 95) * zoom);
        var browse = folderBox.Controls.OfType<Button>().FirstOrDefault();
        if (browse != null) { browse.Left = (int)Math.Round((inner - 88) * zoom); browse.Width = (int)Math.Round(88 * zoom); }

        save.Bounds = ResponsiveBounds(leftX + 14, footerButtonY, (inner - 10) / 2, 34);
        now.Bounds = ResponsiveBounds(leftX + 24 + (inner - 10) / 2, footerButtonY, (inner - 10) / 2, 34);
        status.Bounds = ResponsiveBounds(leftX + 14, pageHeight - 22, inner, 22);
        remove.Bounds = ResponsiveBounds(rightX + colWidth - 114, pageHeight - 28, 100, 28);

        float galleryHeight = galleryPage.ClientSize.Height / zoom;
        galleryHeading.Bounds = ResponsiveBounds(28, 12, Math.Max(180, width * 0.30f), 24);
        galleryCount.Bounds = ResponsiveBounds(28, 34, Math.Max(180, width * 0.30f), 20);
        galleryGrid.Bounds = ResponsiveBounds(28, 58, Math.Max(180, width * 0.30f), Math.Max(120, galleryHeight - 184));
        favoritesTitle.Bounds = ResponsiveBounds(28, galleryHeight - 116, Math.Max(180, width * 0.30f), 20);
        favoritesPath.Bounds = ResponsiveBounds(28, galleryHeight - 90, Math.Max(90, width * 0.30f - 82), 26);
        browseFavorites.Bounds = ResponsiveBounds(28 + Math.Max(90, width * 0.30f - 74), galleryHeight - 92, 74, 28);
        galleryPreview.Bounds = ResponsiveBounds(width * 0.34f, 18, width * 0.62f, Math.Max(160, galleryHeight - 78));
        galleryInfo.Bounds = ResponsiveBounds(width * 0.34f, galleryHeight - 50, width * 0.42f, 22);
        starPicture.Bounds = ResponsiveBounds(width * 0.78f, galleryHeight - 56, width * 0.18f, 34);
        float folderButtonsWidth = Math.Max(180, width * 0.30f);
        float folderButtonWidth = (folderButtonsWidth - 8) / 2f;
        openDownloads.Bounds = ResponsiveBounds(28, galleryHeight - 36, folderButtonWidth, 30);
        openFavorites.Bounds = ResponsiveBounds(28 + folderButtonWidth + 8, galleryHeight - 36, folderButtonWidth, 30);
        Invalidate(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (layoutReady) LayoutResponsive();
    }

    void SelectPage(bool showGallery)
    {
        settingsPage.Visible = !showGallery;
        galleryPage.Visible = showGallery;
        tabStrip.BringToFront();
        settingsTab.BackColor = showGallery ? Card : Violet;
        settingsTab.ForeColor = showGallery ? Muted : Color.White;
        galleryTab.BackColor = showGallery ? Violet : Card;
        galleryTab.ForeColor = showGallery ? Color.White : Muted;
        settingsTab.FlatAppearance.MouseOverBackColor = showGallery ? Field : ControlPaint.Light(Violet, 0.15f);
        galleryTab.FlatAppearance.MouseOverBackColor = showGallery ? ControlPaint.Light(Violet, 0.15f) : Field;
        if (showGallery) RefreshGallery();
    }

    static GraphicsPath Round(Rectangle r, int d)
    {
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // a picture with a sun and mountains
    static void Logo(Graphics g, Rectangle r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = Round(r, r.Width / 3))
        using (var b = new LinearGradientBrush(r, Violet, Cyan, 45f)) g.FillPath(b, p);
        float u = r.Width / 16f;
        Func<float, float, PointF> at_ = (x, y) => new PointF(r.X + x * u, r.Y + y * u);
        g.FillEllipse(Brushes.White, r.X + 9.5f * u, r.Y + 3.5f * u, 3 * u, 3 * u);
        g.FillPolygon(Brushes.White, new[] { at_(2.5f, 12.5f), at_(6.5f, 6.5f), at_(9, 10), at_(10.5f, 8.5f), at_(13.5f, 12.5f) });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(zoom, zoom);
        float width = ClientSize.Width / zoom, height = ClientSize.Height / zoom;
        var head = new Rectangle(0, 0, (int)width, 82);
        using (var b = new LinearGradientBrush(head, Color.FromArgb(52, 34, 120), Back, 0f)) g.FillRectangle(b, head);
        using (var b = new LinearGradientBrush(head, Violet, Cyan, 0f)) g.FillRectangle(b, 0, 80, width, 2);
        Logo(g, new Rectangle(20, 17, 48, 48));
        using (var big = new Font("Segoe UI Semibold", 18))
        using (var small = new Font("Segoe UI", 9.5f))
        using (var ink = new SolidBrush(Ink))
        using (var muted = new SolidBrush(Muted))
        {
            g.DrawString("Vellpix", big, ink, 80, 13);
            g.DrawString("Fresh wallpapers on your schedule", small, muted, 83, 50);
        }
        float colWidth = (width - 42) / 2f;
        foreach (var x in new[] { 14f, 14f + colWidth + 16 })
            using (var p = Round(new Rectangle((int)x, 96, (int)colWidth, Math.Max(1, (int)height - 192)), 16))
            using (var fill = new SolidBrush(Card))
            using (var edge = new Pen(Field)) { g.FillPath(fill, p); g.DrawPath(edge, p); }
    }

    void Add(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); settingsPage.Controls.Add(c); }

    protected override void SetVisibleCore(bool value)
    {
        if (hidden) { if (!IsHandleCreated) CreateHandle(); value = false; }
        base.SetVisibleCore(value);
    }

    void Reveal() { hidden = false; Show(); WindowState = FormWindowState.Normal; Activate(); }

    public void AllowCloseForUpdate() { quitting = true; }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // closing the window keeps the app running in the tray
        if (Installed && !quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        else tray.Visible = false;
        base.OnFormClosing(e);
    }

    void Fill()
    {
        mode.SelectedItem = saved["mode"]; size.SelectedItem = saved["size"]; game.Text = saved["game"];
        content.SelectedItem = saved["content"]; apiKey.Text = saved["key"];
        source.SelectedItem = saved["source"]; category.SelectedItem = saved["category"]; style.SelectedItem = saved["style"]; folder.Text = saved["folder"];
        downloadPath.Text = saved["downloadFolder"]; favoritesPath.Text = saved["favoritesFolder"]; SetNum(downloadLimit, saved["downloadLimit"]);
        SetNum(count, saved["count"]); SetNum(times, saved["times"]); SetNum(gap, saved["gap"]); SetNum(monthly, saved["monthly"]);
        TimeSpan t;
        if (TimeSpan.TryParse(saved["at"], out t)) at.Value = DateTime.Today + t;
        for (int i = 0; i < 7; i++) days[i].Checked = saved["days"].Length == 7 && saved["days"][i] == '1';
    }

    void CommitFavoritesFolder()
    {
        string path = favoritesPath.Text.Trim();
        if (path.Length == 0) return;
        if (SameFolder(path, downloadPath.Text.Trim()))
        {
            MessageBox.Show(this, "Choose a different folder so saved pictures stay outside the download limit.", Text);
            favoritesPath.Text = saved["favoritesFolder"];
            return;
        }
        try
        {
            Directory.CreateDirectory(path);
            saved["favoritesFolder"] = path;
            if (Installed) Write();
            if (galleryPage.Visible) RefreshGallery();
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not save the saved pictures folder.\n" + ex.Message, Text); }
    }
    static void SetNum(NumericUpDown n, string v)
    {
        int x;
        if (int.TryParse(v, out x)) n.Value = Math.Max(n.Minimum, Math.Min(n.Maximum, x));
    }

    Dictionary<string, string> Read()
    {
        return new Dictionary<string, string> {
            { "mode", (string)mode.SelectedItem }, { "count", count.Value.ToString() }, { "times", times.Value.ToString() },
            { "gap", gap.Value.ToString() }, { "monthly", monthly.Value.ToString() }, { "at", at.Value.Hour.ToString("00") + ":" + at.Value.Minute.ToString("00") },
            { "days", new string(days.Select(d => d.Checked ? '1' : '0').ToArray()) },
            { "size", (string)size.SelectedItem }, { "game", game.Text.Trim() },
            { "content", (string)content.SelectedItem }, { "key", apiKey.Text.Trim() },
            { "source", (string)source.SelectedItem }, { "folder", folder.Text.Trim() },
            { "category", (string)category.SelectedItem }, { "style", (string)style.SelectedItem },
            { "downloadFolder", downloadPath.Text.Trim() }, { "downloadLimit", downloadLimit.Value.ToString() },
            { "favoritesFolder", favoritesPath.Text.Trim() } };
    }

    void Row(string text, Control c, int y)
    {
        var label = new Label { Text = text, Bounds = Scaled(0, y + 3, 196, 22) };
        Glyph(label, text.Contains("Time") && !text.Contains("per") || text.Contains("First") ? "\uE823" : text.Contains("per") ? "\uE787" : "\uE72C");
        options.Controls.Add(label);
        Style(c);
        c.Bounds = Scaled(200, y, 100, 28);
        options.Controls.Add(c);
    }
    Rectangle Scaled(int x, int y, int w, int h)
    {
        float f = options.Width / 360f;
        return new Rectangle((int)(x * f), (int)(y * f), (int)(w * f), (int)(h * f));
    }

    void ShowOptions()
    {
        options.Controls.Clear();
        var m = (string)mode.SelectedItem;
        if (m == Modes[0]) Row("Change every (minutes)", count, 0);
        else if (m == Modes[1]) Row("Change every (hours)", count, 0);
        else if (m == Modes[2])
        {
            Row("Times per day", times, 0);
            Row("First change at", at, 34);
            if (times.Value > 1) Row("Hours between changes", gap, 68);
        }
        else if (m == Modes[3])
        {
            for (int i = 0; i < 7; i++) { days[i].Bounds = Scaled((i % 4) * 90, (i / 4) * 30, 85, 28); options.Controls.Add(days[i]); }
            Row("Time", at, 66);
        }
        else
        {
            Row("Times per month", monthly, 0);
            Row("Time", at, 34);
        }
        Preview();
    }

    static IEnumerable<DateTime> Slots(Dictionary<string, string> c, DateTime date)
    {
        var start = date + TimeSpan.Parse(c["at"]);
        if (c["mode"] == Modes[2])
        {
            for (int i = 0; i < int.Parse(c["times"]); i++)
            {
                var x = start.AddHours(i * int.Parse(c["gap"]));
                if (x.Date == date) yield return x;
            }
        }
        else if (c["mode"] == Modes[3])
        {
            if (c["days"][((int)date.DayOfWeek + 6) % 7] == '1') yield return start;
        }
        else
        {
            int n = int.Parse(c["monthly"]);
            for (int i = 0; i < n; i++) if (date.Day == 1 + i * 28 / n) yield return start;
        }
    }

    static bool IsInterval(Dictionary<string, string> c) { return c["mode"] == Modes[0] || c["mode"] == Modes[1]; }

    void Preview()
    {
        var c = Read();
        if ((string)mode.SelectedItem == Modes[2] && options.Controls.Contains(gap) != (times.Value > 1)) { ShowOptions(); return; }
        if (IsInterval(c)) preview.Text = "Changes every " + c["count"] + (c["mode"] == Modes[0] ? " minute(s)." : " hour(s).");
        else if (c["mode"] == Modes[2])
        {
            var list = Slots(c, DateTime.Today).Select(x => x.ToString("HH:mm")).ToList();
            preview.Text = list.Count < times.Value
                ? "Only " + list.Count + " fit before midnight. Start earlier or use a smaller gap."
                : "Changes at " + string.Join(", ", list);
        }
        else if (c["mode"] == Modes[3])
        {
            var names = days.Where(d => d.Checked).Select(d => d.Text).ToArray();
            preview.Text = names.Length == 0 ? "Pick at least one day." : "Changes on " + string.Join(", ", names) + " at " + c["at"];
        }
        else
        {
            int n = (int)monthly.Value;
            preview.Text = "Dates each month: " + string.Join(", ", Enumerable.Range(0, n).Select(i => (1 + i * 28 / n).ToString())) + " at " + c["at"];
        }
        UpdateNextChange();
    }

    void Check()
    {
        var n = DateTime.Now;
        if (DateTime.UtcNow < retryAt) return;
        bool due = last == DateTime.MinValue;
        if (!due && IsInterval(saved))
        {
            int x = int.Parse(saved["count"]);
            due = DateTime.UtcNow - last >= (saved["mode"] == Modes[0] ? TimeSpan.FromMinutes(x) : TimeSpan.FromHours(x));
        }
        else if (!due)
        {
            // due if a scheduled time has passed since the last change (also covers PC being off)
            for (int d = 0; d < 62 && !due; d++)
                due = Slots(saved, n.Date.AddDays(-d)).Any(t => t <= n && t.ToUniversalTime() > last);
        }
        if (due) ChangeSaved();
    }

    DateTime? NextWallpaperTime(Dictionary<string, string> c, DateTime now)
    {
        if (last == DateTime.MinValue) return now;
        if (IsInterval(c))
        {
            int amount = int.Parse(c["count"]);
            var next = last.ToLocalTime().Add(c["mode"] == Modes[0] ? TimeSpan.FromMinutes(amount) : TimeSpan.FromHours(amount));
            return next < now ? now : next;
        }
        for (int day = 0; day < 370; day++)
        {
            var slots = Slots(c, now.Date.AddDays(day)).Where(t => t > now).OrderBy(t => t).ToList();
            if (slots.Count > 0) return slots[0];
        }
        return null;
    }

    void UpdateNextChange()
    {
        if (!Installed) { nextChange.Text = "Install & start to activate the timer."; return; }
        try
        {
            var now = DateTime.Now;
            if (DateTime.UtcNow < retryAt) { nextChange.Text = "Retrying in " + FormatCountdown(retryAt - DateTime.UtcNow); return; }
            var next = NextWallpaperTime(saved, now);
            if (!next.HasValue) { nextChange.Text = "No upcoming change is scheduled."; return; }
            var remaining = next.Value - now;
            nextChange.Text = remaining <= TimeSpan.Zero ? "Changing now · " + next.Value.ToString("ddd HH:mm")
                : "Next change in " + FormatCountdown(remaining) + " · " + next.Value.ToString("ddd HH:mm");
        }
        catch { nextChange.Text = "Next wallpaper change time unavailable."; }
    }

    static string FormatCountdown(TimeSpan remaining)
    {
        long totalSeconds = Math.Max(0, (long)Math.Ceiling(remaining.TotalSeconds));
        long days = totalSeconds / 86400;
        long hours = (totalSeconds % 86400) / 3600;
        long minutes = (totalSeconds % 3600) / 60;
        long seconds = totalSeconds % 60;
        return days > 0 ? days + "d " + hours.ToString("00") + ":" + minutes.ToString("00") + ":" + seconds.ToString("00")
            : (totalSeconds / 3600).ToString("00") + ":" + minutes.ToString("00") + ":" + seconds.ToString("00");
    }

    void Load_()
    {
        try
        {
            var l = File.ReadAllLines(Config);
            if (l.Length == 4 && !l[0].Contains("="))
            {
                // settings from the previous version
                int x = int.Parse(l[0]);
                saved["mode"] = l[1] == "Minutes" ? Modes[0] : (l[1] == "Days" && x == 1) ? Modes[2] : Modes[1];
                saved["count"] = (l[1] == "Days" ? Math.Min(999, x * 24) : x).ToString();
                saved["game"] = l[2];
                last = new DateTime(long.Parse(l[3]), DateTimeKind.Utc);
                return;
            }
            bool hasFavoritesFolder = false;
            foreach (var line in l)
            {
                var p = line.Split(new[] { '=' }, 2);
                if (p[0] == "last") last = new DateTime(long.Parse(p[1]), DateTimeKind.Utc);
                else if (saved.ContainsKey(p[0])) { saved[p[0]] = p[1]; if (p[0] == "favoritesFolder") hasFavoritesFolder = true; }
            }
            if (!hasFavoritesFolder) saved["favoritesFolder"] = Path.Combine(saved["downloadFolder"], "Favorites");
        }
        catch { }
        if (!Sources.Contains(saved["source"])) saved["source"] = Sources[0]; // a source that was removed
    }

    void Write()
    {
        Directory.CreateDirectory(Home);
        File.WriteAllLines(Config, saved.Select(p => p.Key + "=" + p.Value).Concat(new[] { "last=" + last.Ticks }).ToArray());
    }

    void Save()
    {
        if ((string)mode.SelectedItem == Modes[3] && !days.Any(d => d.Checked)) { MessageBox.Show("Pick at least one day.", Text); return; }
        if (!Ready()) return;
        try
        {
            saved = Read();
            last = DateTime.MinValue; retryAt = DateTime.MinValue;
            Directory.CreateDirectory(saved["downloadFolder"]);
            Directory.CreateDirectory(saved["favoritesFolder"]);
            TrimDownloads(saved["downloadFolder"], int.Parse(saved["downloadLimit"]));
            Write();
            if (Installed) { ChangeSaved(); return; }

            // Keep a copy of the user's wallpaper before the installed copy can change it.
            BackupWallpaper();

            File.Copy(Application.ExecutablePath, Exe, true);
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                k.SetValue(Name_, "\"" + Exe + "\" --tray");
            File.WriteAllLines(Shortcut, new[] { "[InternetShortcut]", "URL=" + new Uri(Exe).AbsoluteUri, "IconFile=" + Exe, "IconIndex=0" });
            Program.Release();
            Process.Start(Exe);
            Close();
        }
        catch (Exception ex) { MessageBox.Show("Could not save or install.\n" + ex.Message); }
    }

    static void Put(Panel box, Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); box.Controls.Add(c); }

    void ShowSource()
    {
        int i = source.SelectedIndex;
        bool wall = i == 0, nsfw = wall && IncludesNsfw((string)content.SelectedItem);
        wallhavenBox.Visible = i <= 2; folderBox.Visible = i == 4;
        searchLabel.Text = i == 1 ? "Game name (empty for a random hit)" : i == 2 ? "Search (empty for nebulae)" : "Search (optional)";
        categoryLabel.Visible = category.Visible = contentLabel.Visible = content.Visible = wall;
        styleLabel.Visible = style.Visible = nsfw && category.SelectedIndex != 2; // anime is always drawn
        keyLabel.Visible = apiKey.Visible = getKey.Visible = nsfw;
        info.Visible = i == 3 || i == 5;
        info.Text = i == 5 ? "Rotates through the pictures saved in your favorites folder." : "Random photography at your screen size. No setup or key needed.";
        size.Enabled = i == 0 || i == 3;
    }

    bool Ready()
    {
        string problem = null;
        if (downloadPath.Text.Trim().Length == 0)
            problem = "Choose a folder for downloaded pictures.";
        else if (favoritesPath.Text.Trim().Length == 0)
            problem = "Choose a folder for saved pictures.";
        else if (SameFolder(downloadPath.Text.Trim(), favoritesPath.Text.Trim()))
            problem = "Choose a different folder for saved pictures so they stay outside the download limit.";
        else if (source.SelectedIndex == 0 && IncludesNsfw((string)content.SelectedItem) && apiKey.Text.Trim().Length == 0)
            problem = "Enter your Wallhaven API key to include NSFW results.";
        else if (source.SelectedIndex == 0 && IncludesNsfw((string)content.SelectedItem) && Blocked(game.Text))
            problem = "That search term isn't allowed with NSFW.";
        else if (source.SelectedIndex == 4 && !Directory.Exists(folder.Text.Trim()))
            problem = "Choose a folder that exists.";
        else if (source.SelectedIndex == 5 && (!Directory.Exists(favoritesPath.Text.Trim()) || !Directory.GetFiles(favoritesPath.Text.Trim()).Any(IsPictureFile)))
            problem = "Save at least one picture in your favorites folder first.";
        if (problem != null) MessageBox.Show(problem, Text);
        return problem == null;
    }

    static bool SameFolder(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase); }
        catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }

    static bool Blocked(string text)
    {
        return new[] { "loli", "shota", "teen", "child", "kid", "young", "school", "underage", "petite" }
            .Any(w => text.ToLowerInvariant().Contains(w));
    }

    static bool IncludesNsfw(string rating)
    {
        return rating == Contents[3] || rating == Contents[4] || rating == Contents[5] || rating == Contents[6];
    }

    void ChangeSaved() { Change(new Dictionary<string, string>(saved)); }

    void Change(Dictionary<string, string> c)
    {
        if (busy) return;
        busy = true; now.Enabled = false; status.Text = "Downloading...";
        var bounds = Screen.PrimaryScreen.Bounds;
        var screen = c["size"];
        var res = screen == Sizes[0] || screen == Sizes[1] ? bounds.Width + "x" + bounds.Height : screen.Split(new[] { ' ' })[0];
        ThreadPool.QueueUserWorkItem(delegate
        {
            string message; bool ok = false;
            try { Apply(c, res); ok = true; message = "Wallpaper changed."; }
            catch (Exception ex) { message = ex.Message; }
            try
            {
                BeginInvoke((Action)delegate
                {
                    busy = false; now.Enabled = true; status.Text = message;
                    if (ok) { last = DateTime.UtcNow; retryAt = DateTime.MinValue; if (Installed) try { Write(); } catch { } if (galleryPage.Visible) RefreshGallery(); }
                    else retryAt = DateTime.UtcNow.AddMinutes(5);
                    UpdateNextChange();
                });
            }
            catch { }
        });
    }

    static List<Dictionary<string, object>> Search(WebClient web, string query, string cats, string filter, string rating, string key)
    {
        web.Headers["User-Agent"] = Name_;
        // Wallhaven purity flags are ordered: safe, sketchy, nsfw.
        var purity = rating == Contents[0] ? "100"
            : rating == Contents[1] ? "010"
            : rating == Contents[2] ? "110"
            : rating == Contents[3] ? "001"
            : rating == Contents[4] ? "101"
            : rating == Contents[5] ? "011"
            : "111";
        if (IncludesNsfw(rating))
        {
            web.Headers["X-API-Key"] = key;
            query += " -loli -shota -teen -schoolgirl"; // adults only
        }
        var url = "https://wallhaven.cc/api/v1/search?q=" + Uri.EscapeDataString(query) + "&categories=" + cats + "&purity=" + purity + "&sorting=random" + (filter.Length == 0 ? "" : "&" + filter);
        string body;
        try { body = web.DownloadString(url); }
        catch (WebException ex)
        {
            var response = ex.Response as HttpWebResponse;
            if (response != null && response.StatusCode == HttpStatusCode.Unauthorized) throw new Exception("Wallhaven rejected the API key.");
            throw;
        }
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(body);
        return ((IEnumerable)json["data"]).Cast<Dictionary<string, object>>().ToList();
    }

    static List<Dictionary<string, object>> SearchCategories(WebClient web, string query, string[] categories, string res, string rating, string key)
    {
        var data = new List<Dictionary<string, object>>();
        foreach (var cats in categories)
            data.AddRange(Search(web, query, cats, res.Length == 0 ? "" : "resolutions=" + res, rating, key));
        if (res.Length != 0 && data.Count == 0)
            foreach (var cats in categories)
                data.AddRange(Search(web, query, cats, "atleast=" + res, rating, key));
        return data.GroupBy(x => x.ContainsKey("id") ? Convert.ToString(x["id"]) : (string)x["path"]).Select(x => x.First()).ToList();
    }

    static void Apply(Dictionary<string, string> c, string res)
    {
        if (c["source"] == Sources[4]) { SetWallpaper(FromFolder(c["folder"])); return; }
        if (c["source"] == Sources[5]) { SetWallpaper(FromFolder(c["favoritesFolder"])); return; }
        string file;
        using (var web = new WebClient())
        {
            var from = c["source"];
            var url = from == Sources[1] ? SteamUrl(web, c["game"])
                : from == Sources[2] ? NasaUrl(web, c["game"])
                : from == Sources[3] ? "https://picsum.photos/" + res.Replace('x', '/')
                : WallhavenUrl(web, c, res);
            web.Headers.Remove("X-API-Key"); // only the search needs it
            web.Headers["User-Agent"] = Name_;
            var data = web.DownloadData(url);
            var ext = ImageExtension(data);
            var pictureFolder = c.ContainsKey("downloadFolder") && c["downloadFolder"].Length > 0 ? c["downloadFolder"] : DefaultPictures;
            Directory.CreateDirectory(pictureFolder);
            file = Path.Combine(pictureFolder, "vp-" + DateTime.UtcNow.Ticks + ext);
            File.WriteAllBytes(file, data);
        }
        SetWallpaper(file);
        var folder = c.ContainsKey("downloadFolder") && c["downloadFolder"].Length > 0 ? c["downloadFolder"] : DefaultPictures;
        var limit = c.ContainsKey("downloadLimit") ? int.Parse(c["downloadLimit"]) : 30;
        TrimDownloads(folder, limit);
    }

    static void TrimDownloads(string folder, int limit)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var old in new DirectoryInfo(folder).GetFiles("vp-*", SearchOption.TopDirectoryOnly)
            .OrderByDescending(f => f.LastWriteTimeUtc).Skip(Math.Max(1, limit)))
            try { old.Delete(); } catch { }
    }

    void RefreshGallery()
    {
        string folder = downloadPath.Text.Trim();
        string savedFolder = favoritesPath.Text.Trim();
        galleryFiles.Clear();
        foreach (Control old in galleryGrid.Controls)
        {
            var image = old.Controls.OfType<PictureBox>().FirstOrDefault();
            if (image != null && image.Image != null) { image.Image.Dispose(); image.Image = null; }
            old.Dispose();
        }
        galleryGrid.Controls.Clear();
        if (Directory.Exists(folder))
        {
            var files = Directory.GetFiles(folder, "vp-*", SearchOption.TopDirectoryOnly).ToList();
            if (Directory.Exists(savedFolder)) files.AddRange(Directory.GetFiles(savedFolder, "*", SearchOption.TopDirectoryOnly).Where(IsPictureFile));
            galleryFiles = files.Where(IsPictureFile)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(f => File.GetLastWriteTimeUtc(f)).ToList();
            foreach (var file in galleryFiles) AddGalleryTile(file, savedFolder);
        }
        int savedCount = galleryFiles.Count(f => IsFavorite(f, savedFolder));
        galleryCount.Text = galleryFiles.Count + " pictures  ·  " + savedCount + " saved";
        if (galleryFiles.Count == 0)
        {
            galleryInfo.Text = "No downloaded pictures yet.";
            starPicture.Enabled = false;
            gallerySelectedFile = null;
            if (galleryPreview.Image != null) { galleryPreview.Image.Dispose(); galleryPreview.Image = null; }
        }
        else SelectGalleryFile(galleryFiles[0]);
    }

    void AddGalleryTile(string file, string folder)
    {
        var tile = new Panel { Width = 112, Height = 84, Margin = new Padding(4), Padding = new Padding(2), BackColor = Field, Tag = file, Cursor = Cursors.Hand };
        var image = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Back, Cursor = Cursors.Hand, Tag = file };
        try { using (var sourceImage = Image.FromFile(file)) image.Image = new Bitmap(sourceImage, new Size(108, 80)); }
        catch { }
        image.Click += delegate { SelectGalleryFile(file); };
        tile.Click += delegate { SelectGalleryFile(file); };
        tile.Controls.Add(image);
        if (IsFavorite(file, folder))
        {
            var marker = new Label { Text = "★", AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(82, 2, 22, 22),
                BackColor = Color.FromArgb(220, 25, 28, 48), ForeColor = Color.Gold, Font = new Font("Segoe UI", 10, FontStyle.Bold), Cursor = Cursors.Hand };
            marker.Click += delegate { SelectGalleryFile(file); };
            tile.Controls.Add(marker);
            marker.BringToFront();
        }
        galleryGrid.Controls.Add(tile);
    }

    static bool IsFavorite(string path, string favoritesFolder)
    {
        return string.Equals(Path.GetDirectoryName(path), favoritesFolder, StringComparison.OrdinalIgnoreCase);
    }

    static bool IsPictureFile(string path)
    {
        return new[] { ".jpg", ".jpeg", ".png", ".bmp" }.Contains(Path.GetExtension(path).ToLowerInvariant());
    }

    void SelectGalleryFile(string file)
    {
        if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;
        gallerySelectedFile = file;
        foreach (Control c in galleryGrid.Controls)
            if (c is Panel) c.BackColor = string.Equals(Convert.ToString(c.Tag), file, StringComparison.OrdinalIgnoreCase) ? Violet : Field;
        try
        {
            using (var sourceImage = Image.FromFile(file))
            {
                var next = new Bitmap(sourceImage);
                if (galleryPreview.Image != null) galleryPreview.Image.Dispose();
                galleryPreview.Image = next;
            }
            string favoritesFolder = favoritesPath.Text.Trim();
            bool favorite = IsFavorite(file, favoritesFolder);
            starPicture.Text = favorite ? "★ Saved" : "☆ Save picture";
            starPicture.Enabled = true;
            var info = new FileInfo(file);
            galleryInfo.Text = info.Name + "  •  " + (info.Length / 1024) + " KB" + (favorite ? "  •  Saved" : "");
        }
        catch (Exception ex) { galleryInfo.Text = "Could not preview this picture: " + ex.Message; }
    }

    void ToggleFavorite()
    {
        if (string.IsNullOrEmpty(gallerySelectedFile)) return;
        string folder = downloadPath.Text.Trim();
        string favoritesFolder = favoritesPath.Text.Trim();
        string file = gallerySelectedFile;
        try
        {
            bool favorite = IsFavorite(file, favoritesFolder);
            string targetFolder = favorite ? folder : favoritesFolder;
            Directory.CreateDirectory(targetFolder);
            string targetName = favorite && !Path.GetFileName(file).StartsWith("vp-", StringComparison.OrdinalIgnoreCase)
                ? "vp-" + DateTime.UtcNow.Ticks + Path.GetExtension(file) : Path.GetFileName(file);
            string target = Path.Combine(targetFolder, targetName);
            File.Move(file, target);
            if (favorite) TrimDownloads(folder, int.Parse(saved["downloadLimit"]));
            RefreshGallery();
            SelectGalleryFile(target);
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not update the picture's star.\n" + ex.Message, Text); }
    }

    static string ImageExtension(byte[] d)
    {
        if (d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8) return ".jpg";
        if (d.Length > 3 && d[0] == 0x89 && d[1] == 0x50) return ".png";
        if (d.Length > 3 && d[0] == 0x42 && d[1] == 0x4D) return ".bmp";
        throw new Exception("That source did not return a jpg, png or bmp image.");
    }

    static string WallhavenUrl(WebClient web, Dictionary<string, string> c, string res)
    {
        bool nsfw = IncludesNsfw(c["content"]);
        var query = c["game"];
        if (nsfw && Blocked(query)) throw new Exception("That search term isn't allowed with NSFW.");
        if (query.Length == 0) query = c["category"] == Categories[0] ? "video games" : c["category"] == Categories[1] ? "movies" : "";
        // flags are: general, anime, people
        var cats = c["category"] == Categories[2] ? new[] { "010" }
            : !nsfw ? new[] { c["category"] == Categories[3] ? "111" : "110" }
            : c["style"] == Styles[1] ? new[] { "001" }
            : c["style"] == Styles[2] ? new[] { "010" } : new[] { "001", "010" };
        var data = SearchCategories(web, query, cats, c["size"] == Sizes[1] ? "" : res, c["content"], c["key"]);
        if (data.Count == 0) throw new Exception("No wallpaper found. Try another search, category or size.");

        // The API can return a large batch from one allowed purity much more often
        // than another. Pick a purity group first so mixed settings actually rotate
        // through the requested groups instead of always taking the first result.
        var bits = c["content"] == Contents[0] ? "100"
            : c["content"] == Contents[1] ? "010"
            : c["content"] == Contents[2] ? "110"
            : c["content"] == Contents[3] ? "001"
            : c["content"] == Contents[4] ? "101"
            : c["content"] == Contents[5] ? "011" : "111";
        if (bits[2] == '1' && !data.Any(x => (string)x["purity"] == "nsfw"))
        {
            var adult = SearchCategories(web, query, cats, res, Contents[3], c["key"]);
            data.AddRange(adult);
        }
        var groups = new List<List<Dictionary<string, object>>>();
        var names = new[] { "sfw", "sketchy", "nsfw" };
        for (int i = 0; i < 3; i++)
            if (bits[i] == '1')
            {
                var group = data.Where(x => x.ContainsKey("purity") && (string)x["purity"] == names[i]).ToList();
                if (group.Count > 0) groups.Add(group);
            }
        if (groups.Count == 0) return (string)data[0]["path"];
        List<Dictionary<string, object>> selected;
        lock (wallpaperRandom) selected = groups[wallpaperRandom.Next(groups.Count)];
        int index;
        lock (wallpaperRandom) index = wallpaperRandom.Next(selected.Count);
        return (string)selected[index]["path"];
    }

    static Dictionary<string, object> Json(WebClient web, string url)
    {
        web.Headers["User-Agent"] = Name_;
        return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(web.DownloadString(url));
    }
    static List<Dictionary<string, object>> Items(object o) { return ((IEnumerable)o).Cast<Dictionary<string, object>>().ToList(); }
    static T Pick<T>(IList<T> list)
    {
        if (list.Count == 0) throw new Exception("Nothing found. Try another search.");
        return list[random.Next(list.Count)];
    }

    static string SteamUrl(WebClient web, string name)
    {
        if (name.Length == 0) name = Pick(new[] { "Elden Ring", "Cyberpunk 2077", "The Witcher 3", "Red Dead Redemption 2", "Hollow Knight", "God of War", "Forza Horizon 5" });
        var found = Items(Json(web, "https://store.steampowered.com/api/storesearch/?cc=us&l=en&term=" + Uri.EscapeDataString(name))["items"]);
        if (found.Count == 0) throw new Exception("Steam has no game by that name.");
        var id = found[0]["id"].ToString(); // best match
        var app = (Dictionary<string, object>)Json(web, "https://store.steampowered.com/api/appdetails?filters=screenshots&appids=" + id)[id];
        var info = app.ContainsKey("data") ? app["data"] as Dictionary<string, object> : null;
        if (info == null || !info.ContainsKey("screenshots")) throw new Exception("Steam has no screenshots for that game.");
        return (string)Pick(Items(info["screenshots"]))["path_full"];
    }

    static string NasaUrl(WebClient web, string query)
    {
        if (query.Length == 0) query = "nebula";
        var result = (Dictionary<string, object>)Json(web, "https://images-api.nasa.gov/search?media_type=image&q=" + Uri.EscapeDataString(query))["collection"];
        var manifest = (string)Pick(Items(result["items"]))["href"];
        web.Headers["User-Agent"] = Name_;
        var files = new JavaScriptSerializer().Deserialize<string[]>(web.DownloadString(manifest.Replace(" ", "%20")));
        var jpg = files.FirstOrDefault(f => f.EndsWith("~large.jpg")) ?? files.FirstOrDefault(f => f.EndsWith(".jpg"));
        if (jpg == null) throw new Exception("That NASA picture has no jpg. Try again.");
        return jpg.Replace(" ", "%20");
    }

    static readonly Random random = new Random();
    static string lastPick;

    static string FromFolder(string path)
    {
        var files = Directory.GetFiles(path).Where(f => new[] { ".jpg", ".jpeg", ".png", ".bmp" }.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        if (files.Count == 0) throw new Exception("No pictures in that folder.");
        if (files.Count > 1) files.Remove(lastPick);
        return lastPick = files[random.Next(files.Count)];
    }

    static void SetWallpaper(string file)
    {
        // "Fill" so the picture covers the screen
        using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            if (k != null) { k.SetValue("WallpaperStyle", "10"); k.SetValue("TileWallpaper", "0"); }
        if (!SystemParametersInfo(20, 0, file, 3)) throw new Exception("Windows could not set the wallpaper.");
    }

    static void BackupWallpaper()
    {
        try { File.Delete(WallpaperBackup); } catch { }
        string current = null, style = "10", tile = "0";
        using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
        {
            if (k != null)
            {
                current = Convert.ToString(k.GetValue("Wallpaper", ""));
                style = Convert.ToString(k.GetValue("WallpaperStyle", "10"));
                tile = Convert.ToString(k.GetValue("TileWallpaper", "0"));
            }
        }
        if (string.IsNullOrWhiteSpace(current) || !File.Exists(current)) return;

        Directory.CreateDirectory(Home);
        // Use a fresh destination so a previous backup that Windows is displaying
        // cannot block this install. If the wallpaper already lives in Home, keep
        // that file in place instead of trying to copy it onto itself.
        string backup = string.Equals(Path.GetDirectoryName(current), Home, StringComparison.OrdinalIgnoreCase)
            ? current
            : Path.Combine(Home, "original-wallpaper-" + Guid.NewGuid().ToString("N") + Path.GetExtension(current));
        if (!string.Equals(current, backup, StringComparison.OrdinalIgnoreCase)) File.Copy(current, backup);
        File.WriteAllLines(WallpaperBackup, new[] { Path.GetFileName(backup), style, tile });
    }

    static bool RestoreWallpaper(string downloadFolder)
    {
        if (!File.Exists(WallpaperBackup)) return false;
        var lines = File.ReadAllLines(WallpaperBackup);
        if (lines.Length < 3) throw new Exception("The saved wallpaper information is incomplete.");
        string fileName = Path.GetFileName(lines[0]);
        string file = Path.Combine(Home, fileName);
        if (!File.Exists(file)) throw new Exception("The saved wallpaper file is missing.");
        Directory.CreateDirectory(downloadFolder);
        string restored = Path.Combine(downloadFolder, "original-wallpaper-" + Guid.NewGuid().ToString("N") + Path.GetExtension(file));
        File.Copy(file, restored);
        using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            if (k != null) { k.SetValue("WallpaperStyle", lines[1]); k.SetValue("TileWallpaper", lines[2]); }
        if (!SystemParametersInfo(20, 0, restored, 3))
        {
            try { File.Delete(restored); } catch { }
            throw new Exception("Windows could not restore the saved wallpaper.");
        }
        return true;
    }

    void Uninstall()
    {
        var choice = MessageBox.Show("Remove Vellpix and its settings?\n\nYes: restore your wallpaper and uninstall\nNo: uninstall and keep the current wallpaper\nCancel: keep Vellpix installed", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (choice == DialogResult.Cancel) return;
        if (choice == DialogResult.Yes)
        {
            try
            {
                if (!RestoreWallpaper(saved["downloadFolder"]))
                    MessageBox.Show(this, "No saved wallpaper backup was found. Vellpix will still be uninstalled.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not restore the saved wallpaper, so Vellpix will stay installed.\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(Name_, false);
        try { File.Delete(Shortcut); File.Delete(Config); } catch { }
        // delete the exe after this process has closed
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 4 >nul & del \"" + Exe + "\" & rmdir /s /q \"" + Home + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        quitting = true; Close();
    }

    static class Program
    {
        static Mutex mutex;
        public static void Release() { if (mutex != null) { mutex.Close(); mutex = null; } }

        const string UpdateApi = "https://api.github.com/repos/LordKriz/Vellpix/contents/Vellpix.exe?ref=main";

        // Compare the running executable with the Git blob published in the repository.
        static void CheckForUpdate(App form, string[] args)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string url = null;
                string remoteSha = null;
                try
                {
                    using (var web = new WebClient())
                    {
                        web.Headers["User-Agent"] = Name_;
                        web.Headers["Accept"] = "application/vnd.github+json";
                        var info = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(web.DownloadString(UpdateApi));
                        remoteSha = Convert.ToString(info["sha"]);
                        var localBytes = File.ReadAllBytes(Application.ExecutablePath);
                        var prefix = System.Text.Encoding.ASCII.GetBytes("blob " + localBytes.Length + "\0");
                        byte[] blob = new byte[prefix.Length + localBytes.Length];
                        Buffer.BlockCopy(prefix, 0, blob, 0, prefix.Length);
                        Buffer.BlockCopy(localBytes, 0, blob, prefix.Length, localBytes.Length);
                        string localSha;
                        using (var sha = System.Security.Cryptography.SHA1.Create())
                            localSha = BitConverter.ToString(sha.ComputeHash(blob)).Replace("-", "").ToLowerInvariant();
                        if (string.Equals(remoteSha, localSha, StringComparison.OrdinalIgnoreCase)) return;
                        url = Convert.ToString(info["download_url"]);
                    }
                }
                catch { return; } // Offline or GitHub unavailable: keep starting normally.

                try
                {
                    form.BeginInvoke((Action)delegate
                    {
                        if (form.IsDisposed) return;
                        if (MessageBox.Show(form, "A newer version of Vellpix is available. Update now?", "Vellpix update", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
                        try
                        {
                            string target = Application.ExecutablePath;
                            string staged = Path.Combine(Path.GetTempPath(), "Vellpix-update-" + Guid.NewGuid().ToString("N") + ".exe");
                            using (var web = new WebClient()) { web.Headers["User-Agent"] = Name_; web.DownloadFile(url, staged); }
                            var downloaded = File.ReadAllBytes(staged);
                            var prefix = System.Text.Encoding.ASCII.GetBytes("blob " + downloaded.Length + "\0");
                            byte[] blob = new byte[prefix.Length + downloaded.Length];
                            Buffer.BlockCopy(prefix, 0, blob, 0, prefix.Length);
                            Buffer.BlockCopy(downloaded, 0, blob, prefix.Length, downloaded.Length);
                            string downloadedSha;
                            using (var sha = System.Security.Cryptography.SHA1.Create())
                                downloadedSha = BitConverter.ToString(sha.ComputeHash(blob)).Replace("-", "").ToLowerInvariant();
                            if (!string.Equals(downloadedSha, remoteSha, StringComparison.OrdinalIgnoreCase))
                                throw new Exception("The downloaded update did not match GitHub's file hash. Try again.");
                            string script = Path.Combine(Path.GetTempPath(), "Vellpix-update-" + Guid.NewGuid().ToString("N") + ".cmd");
                            string launchArgs = string.Join(" ", args.Select(a => "\"" + a.Replace("\"", "\\\"") + "\""));
                            File.WriteAllText(script, "@echo off\r\ntimeout /t 2 /nobreak >nul\r\ncopy /y \"" + staged + "\" \"" + target + "\" >nul\r\nstart \"\" \"" + target + "\" " + launchArgs + "\r\ndel \"" + staged + "\"\r\ndel \"%~f0\"\r\n");
                            Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
                            form.AllowCloseForUpdate();
                            Application.Exit();
                        }
                        catch (Exception ex) { MessageBox.Show(form, "Could not update Vellpix.\n" + ex.Message, "Vellpix update"); }
                    });
                }
                catch { }
            });
        }


        // Already installed: never reinstall. Update the installed copy if this one differs, then open it.
        static void OpenInstalled()
        {
            try
            {
                if (!File.ReadAllBytes(Application.ExecutablePath).SequenceEqual(File.ReadAllBytes(Exe)))
                {
                    foreach (var p in Process.GetProcessesByName(Name_))
                    {
                        try
                        {
                            if (string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); }
                        }
                        catch { }
                    }
                    File.Copy(Application.ExecutablePath, Exe, true);
                    MessageBox.Show("Vellpix was updated. Your settings are kept.", "Vellpix");
                }
                Process.Start(Exe);
            }
            catch (Exception ex) { MessageBox.Show("Could not open the installed app.\n" + ex.Message, "Vellpix"); }
        }

        public static void Run(string[] args)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            if (!Installed && File.Exists(Exe)) { OpenInstalled(); return; }
            EventWaitHandle show = null;
            if (Installed)
            {
                bool first;
                mutex = new Mutex(true, Name_ + "Mutex", out first);
                show = new EventWaitHandle(false, EventResetMode.AutoReset, Name_ + "Show");
                if (!first) { show.Set(); return; }
            }
            var form = new App(args.Contains("--tray"));
            form.Load += delegate { CheckForUpdate(form, args); };
            if (show != null)
            {
                var handle = form.Handle;
                new Thread(delegate() { while (true) { show.WaitOne(); try { form.BeginInvoke((Action)form.Reveal); } catch { } } }) { IsBackground = true }.Start();
            }
            Application.Run(form);
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        try
        {
            Application.ThreadException += (o, e) => MessageBox.Show(e.Exception.ToString(), "Vellpix error");
            Program.Run(args);
        }
        catch (Exception ex) { MessageBox.Show(ex.ToString(), "Vellpix error"); }
    }
}
