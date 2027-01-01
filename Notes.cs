using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace FloatingDock
{
    class QuickNote { public string Text { get; set; } = ""; public DateTime Time { get; set; } = DateTime.Now; public bool Done { get; set; } public int Color { get; set; } }

    /// <summary>v2.3 hizli notlar: yalniz bu bilgisayarda, DataDir\notlar.json. Yazim once gecici dosyaya, sonra yerine.</summary>
    static class Notes
    {
        static readonly string FilePath = Path.Combine(Store.DataDir, "notlar.json");
        static List<QuickNote> items;
        public const int MaxText = 4000, MaxNotes = 200;
        public static QuickNote Removed { get; private set; }
        static int removedAt;

        public static List<QuickNote> Items
        {
            get
            {
                if (items != null) return items;
                try { items = File.Exists(FilePath) ? JsonSerializer.Deserialize<List<QuickNote>>(File.ReadAllText(FilePath)) : null; }
                catch (Exception ex)
                {
                    Program.Log(ex); // okunamayan dosyanin ustune yazma: kenara al
                    try { File.Copy(FilePath, FilePath + ".bozuk", true); } catch (Exception e2) { Program.Log(e2); }
                }
                items ??= new List<QuickNote>(); items.RemoveAll(n => n?.Text == null);
                return items;
            }
        }

        static void Save()
        {
            try
            {
                Directory.CreateDirectory(Store.DataDir);
                File.WriteAllText(FilePath + ".yeni", JsonSerializer.Serialize(Items)); File.Move(FilePath + ".yeni", FilePath, true);
            }
            catch (Exception ex) { Program.Log(ex); Hub.Toast(Dil.T("Not kaydedilemedi"), Dil.T("Diskte yer var mı, bir bak"), null, "\uE783"); }
        }

        public static bool Full => Items.Count >= MaxNotes;
        public static bool Add(string text)
        {
            text = text.Trim(); if (text.Length == 0 || Full) return false;
            Items.Insert(0, new QuickNote { Text = text, Color = (Items.Count > 0 ? Items[0].Color + 1 : 0) % 6 }); Save(); return true;
        }
        public static void Edit(QuickNote n, string text) { text = text.Trim(); if (text.Length == 0) return; n.Text = text; n.Time = DateTime.Now; Save(); }
        public static void Toggle(QuickNote n) { n.Done = !n.Done; Save(); }
        public static void Remove(QuickNote n) { removedAt = Items.IndexOf(n); if (removedAt < 0) return; Removed = n; Items.RemoveAt(removedAt); Save(); }
        public static void Undo() { if (Removed == null) return; Items.Insert(Math.Min(removedAt, Items.Count), Removed); Removed = null; Save(); }
        public static void Forget() => Removed = null;

        /// <summary>Ekran goruntusu icin ornekler (diske yazilmaz).</summary>
        public static void Demo() => items = new List<QuickNote>
        {
            new QuickNote { Text = Dil.T("Matematik ödevi: sayfa 42, ilk 10 soru"), Color = 1, Time = DateTime.Now.AddMinutes(-4) },
            new QuickNote { Text = Dil.T("Ablama fotoğrafları at"), Color = 5, Time = DateTime.Now.AddMinutes(-38) },
            new QuickNote { Text = Dil.T("Süt, ekmek, yumurta\nÇilek (varsa)"), Color = 3, Time = DateTime.Now.AddHours(-3) },
            new QuickNote { Text = Dil.T("Kütüphane kitabını geri ver"), Color = 2, Done = true, Time = DateTime.Now.AddDays(-1) },
        };
    }

    /// <summary>Dock'taki not dugmesinin paneli: yaz, Enter'a bas. Nota tiklayinca duzenlenir.</summary>
    class NotesFlyout : Flyout
    {
        readonly TextBox box = new TextBox();
        readonly TextBlock hint = Text(Dil.T("Aklındakini yaz, Enter'a bas"), Theme.Body, Theme.TextTertiary);
        readonly StackPanel list = new StackPanel(), foot = new StackPanel();
        QuickNote editing;

        public NotesFlyout() : base("FloatingDockNotes")
        {
            Width = 380;
            var root = new StackPanel();
            var head = new StackPanel { Margin = new Thickness(2, 0, 0, 10) }; head.Children.Add(SectionTitle(Dil.T("Hızlı notlar"))); root.Children.Add(head);
            box.FontSize = Theme.Body; box.FontFamily = Theme.Ui; box.Foreground = Theme.Fg(); box.CaretBrush = Theme.Fg(); box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0);
            box.TextWrapping = TextWrapping.Wrap; box.MaxHeight = 120; box.MaxLength = Notes.MaxText; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            System.Windows.Automation.AutomationProperties.SetName(box, Dil.T("Yeni not"));
            box.TextChanged += (s, e) => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            box.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && editing != null) { e.Handled = true; editing = null; box.Text = ""; Render(); return; }
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) { int at = box.SelectionStart; box.SelectedText = "\n"; box.SelectionLength = 0; box.CaretIndex = at + 1; } else Commit();
            };
            hint.IsHitTestVisible = false; hint.Margin = new Thickness(3, 0, 0, 0);
            var g = new Grid { MinHeight = 24 }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            box.VerticalAlignment = hint.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(box); g.Children.Add(hint);
            var ok = IconButton("\uE73E", Dil.T("Kaydet (Enter)"), Commit, 30, 13); Grid.SetColumn(ok, 1); ok.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(ok);
            root.Children.Add(new Border { CornerRadius = new CornerRadius(Theme.RadiusMd), Background = Theme.Brush(Theme.Field), Padding = new Thickness(10, 6, 6, 6), Margin = new Thickness(0, 0, 0, 10), Child = g });
            root.Children.Add(foot);
            root.Children.Add(new ScrollViewer { Content = list, MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, PanningMode = PanningMode.VerticalOnly, Focusable = false });
            SetBody(root);
        }

        // yazarken panel kapanirsa yarim yazi kaybolmaz: kutuda kalir
        protected override void OnOpening()
        {
            Notes.Forget(); Render();
            Dispatcher.BeginInvoke(new Action(() => { Keyboard.Focus(box); box.CaretIndex = box.Text.Length; }), DispatcherPriority.Input);
        }

        void Commit()
        {
            if (box.Text.Trim().Length == 0) return;
            if (editing != null && Notes.Items.Contains(editing)) Notes.Edit(editing, box.Text);
            else if (!Notes.Add(box.Text)) { Line(Dil.F("En çok {0} not olur. Önce birkaçını sil", Notes.MaxNotes), null, null); return; }
            editing = null; box.Text = ""; Notes.Forget(); Render(); Keyboard.Focus(box);
        }

        void Line(string text, string link, Action click)
        {
            foot.Children.Clear();
            var g = new Grid { Margin = new Thickness(4, 0, 0, 8) };
            var t = Text(text, Theme.Caption, Theme.TextSecondary); t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(t);
            if (link != null) { var b = SecondaryButton(link, click); b.HorizontalAlignment = HorizontalAlignment.Right; g.Children.Add(b); }
            foot.Children.Add(g);
        }

        void Render()
        {
            foot.Children.Clear();
            if (editing != null) Line(Dil.T("Notu düzenliyorsun"), Dil.T("Vazgeç"), () => { editing = null; box.Text = ""; Render(); });
            else if (Notes.Removed != null) Line(Dil.T("Not silindi"), Dil.T("Geri al"), () => { Notes.Undo(); Render(); });
            list.Children.Clear();
            foreach (var n in Notes.Items.OrderBy(n => n.Done)) list.Children.Add(Item(n));
            if (list.Children.Count > 0) return;
            var t = Text(Dil.T("Henüz not yok. Yukarıya yaz, Enter'a bas. Alt satır için Shift + Enter."), Theme.Body, Theme.TextTertiary);
            t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 6, 4, 10); list.Children.Add(t);
        }

        UIElement Item(QuickNote n)
        {
            var (fill, ink) = Theme.PastelColors((Theme.Pastel)(((n.Color % 6) + 6) % 6)); var pen = Theme.Brush(ink);
            var g = new Grid { Margin = new Thickness(6, 8, 6, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border Btn(string glyph, string tip, Action a, int col)
            {
                var b = IconButton(glyph, tip, a, 30, 14); b.VerticalAlignment = VerticalAlignment.Top; if (b.Child is Border { Child: TextBlock tb }) tb.Foreground = pen; Grid.SetColumn(b, col); g.Children.Add(b); return b;
            }
            Btn(n.Done ? "\uE73D" : "\uE739", n.Done ? Dil.T("Yapılmadı yap") : Dil.T("Yapıldı"), () => { Notes.Toggle(n); Render(); }, 0);
            var sp = new StackPanel { Margin = new Thickness(6, 4, 6, 2) };
            var t = Text(n.Text, Theme.Body); t.Foreground = pen; t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxHeight = 116; if (n.Done) t.TextDecorations = TextDecorations.Strikethrough;
            var w = Text(Hub.Ago(n.Time), Theme.Caption); w.Foreground = pen; w.Opacity = 0.75; w.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(t); sp.Children.Add(w); Grid.SetColumn(sp, 1); g.Children.Add(sp);
            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top }; Grid.SetColumn(acts, 2); g.Children.Add(acts);
            void Act(string glyph, string tip, Action a) { var b = Btn(glyph, tip, a, 2); g.Children.Remove(b); acts.Children.Add(b); }
            if (PhoneSync.Connected) Act("\uE8EA", Dil.T("Telefonun panosuna gönder"), () => { if (PhoneSync.Send(new JsonObject { ["t"] = "clip", ["text"] = n.Text })) Hub.Toast(Dil.T("Not telefona gönderildi"), Dil.T("Telefonda yapıştırabilirsin")); });
            Act("\uE74D", Dil.T("Sil"), () => { if (editing == n) { editing = null; box.Text = ""; } Notes.Remove(n); Render(); });
            var card = Clickable(g, () => { if (editing == null && box.Text.Trim().Length > 0) Notes.Add(box.Text); /* yarim yazi kaybolmasin */ Notes.Forget(); editing = n; box.Text = n.Text; Render(); Keyboard.Focus(box); box.CaretIndex = box.Text.Length; }, Theme.RadiusLg);
            var wrap = new Border { CornerRadius = new CornerRadius(Theme.RadiusLg), Background = Theme.Brush(fill), Margin = new Thickness(0, 0, 0, 7), Child = card, Opacity = n.Done ? 0.6 : 1 };
            System.Windows.Automation.AutomationProperties.SetName(card, Dil.F("Notu düzenle: {0}", n.Text.Length > 60 ? n.Text[..60] : n.Text));
            return wrap;
        }
    }
}
