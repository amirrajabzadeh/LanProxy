using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace LanProxy
{
    /// <summary>The client's program page: a searchable list with a switch per program and the kill switch.</summary>
    internal sealed class AppList : Panel
    {
        private sealed class Entry
        {
            public string Path;
            public string Name;
            public bool On;
            public bool Saved;
            public Bitmap Icon;
        }

        private readonly Settings settings;
        private readonly Func<int, int> s;
        private readonly Font normal;
        private readonly Font small;
        private readonly TextBox search = new TextBox { BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Surface, ForeColor = Theme.Ink };
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<KeyValuePair<Rectangle, Entry>> rows = new List<KeyValuePair<Rectangle, Entry>>();
        private Rectangle addArea;
        private Rectangle killArea;
        private int offset;

        /// <summary>The choice of programs or the kill switch changed.</summary>
        public event Action Changed = delegate { };

        public AppList(Settings settings, Func<int, int> s, Font normal, Font small)
        {
            this.settings = settings;
            this.s = s;
            this.normal = normal;
            this.small = small;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Back;
            Controls.Add(search);
            search.TextChanged += (o, e) => { offset = 0; Invalidate(); };

            var saved = settings.Apps.Split('|');
            for (int i = 0; i + 1 < saved.Length; i += 2)
                entries.Add(new Entry { Path = saved[i], Name = NameOf(saved[i]), On = saved[i + 1] == "1", Saved = true });
        }

        public List<string> Chosen()
        {
            return entries.Where(e => e.On).Select(e => e.Path).ToList();
        }

        public void Label(string searchHint)
        {
            Cue(searchHint);
            RightToLeft = search.RightToLeft = L.Rtl ? RightToLeft.Yes : RightToLeft.No;
            Invalidate();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string text);

        private void Cue(string text)
        {
            if (search.IsHandleCreated) SendMessage(search.Handle, 0x1501, (IntPtr)1, text); // EM_SETCUEBANNER
            else search.HandleCreated += (o, e) => SendMessage(search.Handle, 0x1501, (IntPtr)1, text);
        }

        private static string NameOf(string path)
        {
            try
            {
                var description = FileVersionInfo.GetVersionInfo(path).FileDescription;
                if (!string.IsNullOrWhiteSpace(description)) return description.Trim();
            }
            catch (FileNotFoundException) { } // the program was removed or moved
            catch (ArgumentException) { }
            return System.IO.Path.GetFileNameWithoutExtension(path);
        }

        /// <summary>Adds the programs that have a window right now to those already in the list.</summary>
        public void Reload()
        {
            entries.RemoveAll(e => !e.Saved);
            var skip = new[] { "explorer.exe", "applicationframehost.exe", "textinputhost.exe", "systemsettings.exe", "lanproxy.exe" };
            foreach (var process in Process.GetProcesses())
                using (process)
                {
                    string path;
                    try
                    {
                        if (process.MainWindowHandle == IntPtr.Zero) continue;
                        path = process.MainModule.FileName;
                    }
                    catch (System.ComponentModel.Win32Exception) { continue; } // belongs to another account
                    catch (InvalidOperationException) { continue; }            // ended meanwhile
                    if (skip.Contains(System.IO.Path.GetFileName(path).ToLowerInvariant())) continue;
                    if (entries.Any(e => string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
                    entries.Add(new Entry { Path = path, Name = NameOf(path) });
                }
            Invalidate();
        }

        private void Save()
        {
            settings.Apps = string.Join("|", entries.Where(e => e.Saved).Select(e => e.Path + "|" + (e.On ? "1" : "0")));
            Changed();
        }

        private void Add()
        {
            using (var dialog = new OpenFileDialog { Filter = "*.exe|*.exe", DereferenceLinks = true })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                var entry = entries.FirstOrDefault(e => string.Equals(e.Path, dialog.FileName, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                {
                    entry = new Entry { Path = dialog.FileName, Name = NameOf(dialog.FileName) };
                    entries.Add(entry);
                }
                entry.On = entry.Saved = true;
                search.Text = "";
                offset = 0;
                Save();
                Invalidate();
            }
        }

        public void Wheel(int delta)
        {
            offset -= delta / 120 * s(44);
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            search.Bounds = new Rectangle(s(24), s(8), Math.Max(0, ClientSize.Width - s(48)), search.PreferredHeight);
        }

        private void Switch(Graphics g, Rectangle row, bool on)
        {
            var track = new Rectangle(L.Rtl ? row.X + s(12) : row.Right - s(48), row.Y + (row.Height - s(20)) / 2, s(36), s(20));
            Theme.Fill(g, on ? Theme.Accent : Theme.Line, track, s(10));
            // the knob sits at the end of the reading direction when on
            bool right = on != L.Rtl;
            using (var brush = new SolidBrush(on ? Theme.OnAccent : Theme.Muted))
                g.FillEllipse(brush, right ? track.Right - s(18) : track.X + s(2), track.Y + s(2), s(16), s(16));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int width = ClientSize.Width - s(48);
            var near = L.Rtl ? TextFormatFlags.Right : TextFormatFlags.Left;

            killArea = new Rectangle(s(24), ClientSize.Height - s(60), width, s(56));
            addArea = new Rectangle(s(24), killArea.Y - s(46), width, s(40));
            // what a switch means depends on the mode
            var hint = new Rectangle(s(24), search.Bottom + s(4), width, s(20));
            Theme.Text(g, L.T("switch_" + settings.Mode), small, Theme.Accent, hint, near, L.Rtl);
            var list = new Rectangle(s(24), hint.Bottom + s(4), width, addArea.Y - hint.Bottom - s(10));

            var shown = entries.Where(x => search.Text.Length == 0 ||
                    x.Name.IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    System.IO.Path.GetFileName(x.Path).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderByDescending(x => x.Saved).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            offset = Math.Max(0, Math.Min(offset, shown.Count * s(44) - list.Height));

            rows.Clear();
            g.SetClip(list);
            for (int i = 0; i < shown.Count; i++)
            {
                var row = new Rectangle(list.X, list.Y + i * s(44) - offset, list.Width, s(40));
                if (row.Bottom < list.Y || row.Y > list.Bottom) continue;
                var entry = shown[i];
                Theme.Card(g, row, s(12));
                if (entry.Icon == null)
                    try
                    {
                        using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(entry.Path)) entry.Icon = icon.ToBitmap();
                    }
                    catch (Exception) { entry.Icon = new Bitmap(1, 1); }
                var picture = new Rectangle(L.Rtl ? row.Right - s(36) : row.X + s(12), row.Y + s(8), s(24), s(24));
                if (entry.Icon.Width > 1) g.DrawImage(entry.Icon, picture);
                var text = new Rectangle(row.X + s(56), row.Y, row.Width - s(104), row.Height);
                if (L.Rtl) text.X = row.Right - s(44) - text.Width;
                else text.X = row.X + s(44);
                Theme.Text(g, entry.Name, normal, Theme.Ink, text, near | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping);
                Switch(g, row, entry.On);
                rows.Add(new KeyValuePair<Rectangle, Entry>(Rectangle.Intersect(row, list), entry));
            }
            g.ResetClip();
            if (shown.Count == 0) Theme.Text(g, L.T("emptyList"), small, Theme.Muted, list, rtl: L.Rtl);

            using (var pen = new Pen(Theme.Accent) { DashStyle = DashStyle.Dash })
            using (var path = Theme.Round(addArea, s(12))) g.DrawPath(pen, path);
            Theme.Text(g, "+  " + L.T("addProgram"), normal, Theme.Accent, addArea, rtl: L.Rtl);

            Theme.Card(g, killArea, s(12));
            var label = new Rectangle(L.Rtl ? killArea.X + s(56) : killArea.X + s(14), killArea.Y + s(5), killArea.Width - s(70), s(24));
            Theme.Text(g, L.T("killSwitch"), normal, Theme.Ink, label, near, L.Rtl);
            label.Y += s(23);
            Theme.Text(g, L.T("killHint"), small, Theme.Muted, label, near, L.Rtl);
            Switch(g, killArea, settings.KillSwitch);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (addArea.Contains(e.Location)) { Add(); return; }
            if (killArea.Contains(e.Location))
            {
                settings.KillSwitch = !settings.KillSwitch;
                Changed();
                Invalidate();
                return;
            }
            foreach (var row in rows)
            {
                if (!row.Key.Contains(e.Location)) continue;
                row.Value.On = !row.Value.On;
                row.Value.Saved = true;
                Save();
                Invalidate();
                return;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool over = addArea.Contains(e.Location) || killArea.Contains(e.Location) || rows.Any(r => r.Key.Contains(e.Location));
            Cursor = over ? Cursors.Hand : Cursors.Default;
        }
    }
}
