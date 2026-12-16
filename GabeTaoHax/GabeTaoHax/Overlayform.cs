using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace GabeTaoHax
{
    public class OverlayForm : Form
    {
        private static readonly Color KeyColor = Color.FromArgb(1, 2, 3);
        private const float UnitsPerMeter = 52.49f;

        private Config _cfg;
        private Thread _thread;
        private volatile bool _running;
        private volatile bool _closing;
        private int _paintFailures;

        private IntPtr _gameWnd = IntPtr.Zero;
        private int _cw = -1;
        private int _ch = -1;
        private int _cx = -1;
        private int _cy = -1;

        private readonly Dictionary<string, SolidBrush> _brushes = new Dictionary<string, SolidBrush>();
        private readonly Dictionary<string, Pen> _pens = new Dictionary<string, Pen>();
        private Font _fontSmall;
        private Font _fontBold;

        private readonly int[] _lastKey = new int[256];

        private string _configPath;
        private string _dumpPath;
        private string _hexPath;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = KeyColor;
            TransparencyKey = KeyColor;
            DoubleBuffered = true;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);

            string folder = AppDomain.CurrentDomain.BaseDirectory;
            _configPath = Path.Combine(folder, "gabetoahax.json");
            _dumpPath = Path.Combine(folder, "gabetoahax-dump.json");
            _hexPath = Path.Combine(folder, "gabetoahax-hex.txt");

            Log.FilePath = Path.Combine(folder, "gabetoahax.log");
            Log.Line("startup");

            _cfg = Config.Load(_configPath);
            if (_cfg.PanelTop <= 0) _cfg.PanelTop = (int)(Screen.PrimaryScreen.Bounds.Height * 0.34f);

            Targets.Load(Path.Combine(folder, "targets.json"));
            Offsets.Load(folder);

            _fontSmall = new Font("Consolas", 7.5f, FontStyle.Regular, GraphicsUnit.Point);
            _fontBold = new Font("Consolas", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT |
                              Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            SetBounds(0, 0, Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height);

            _running = true;
            _thread = new Thread(RenderLoop);
            _thread.IsBackground = true;
            _thread.Priority = ThreadPriority.AboveNormal;
            _thread.Start();
        }

        private static IntPtr FindGameWindow()
        {
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("cs2"))
            {
                if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle;
            }
            return IntPtr.Zero;
        }

        private void FollowGame()
        {
            if (_gameWnd == IntPtr.Zero || !Native.IsWindow(_gameWnd))
                _gameWnd = FindGameWindow();

            if (_gameWnd == IntPtr.Zero) return;
            if (Native.IsIconic(_gameWnd)) return;

            RECT rc;
            if (!Native.GetClientRect(_gameWnd, out rc)) return;
            if (rc.Right < 200 || rc.Bottom < 200) return;

            POINT pt = new POINT();
            if (!Native.ClientToScreen(_gameWnd, ref pt)) return;

            if (rc.Right == _cw && rc.Bottom == _ch && pt.X == _cx && pt.Y == _cy) return;

            _cw = rc.Right;
            _ch = rc.Bottom;
            _cx = pt.X;
            _cy = pt.Y;

            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(delegate { SetBounds(_cx, _cy, _cw, _ch); }));
            }
            catch { }
        }

        private SolidBrush Brush(int a, int r, int g, int b)
        {
            string key = a + "_" + r + "_" + g + "_" + b;
            SolidBrush brush;
            if (_brushes.TryGetValue(key, out brush)) return brush;
            brush = new SolidBrush(Color.FromArgb(a, r, g, b));
            _brushes[key] = brush;
            return brush;
        }

        private Pen GetPen(int a, int r, int g, int b, float width)
        {
            string key = a + "_" + r + "_" + g + "_" + b + "_" + width;
            Pen pen;
            if (_pens.TryGetValue(key, out pen)) return pen;
            pen = new Pen(Color.FromArgb(a, r, g, b), width);
            _pens[key] = pen;
            return pen;
        }

        private void RenderLoop()
        {
            Native.timeBeginPeriod(1);
            int tick = 0;
            try
            {
                while (_running && !_closing)
                {
                    try
                    {
                        tick++;
                        PollKeys();
                        FollowGame();

                        GameData.Update();

                        if (_cfg.Radar && (tick % 3) == 0) GameData.ApplyRadar();
                        if (_cfg.NoFlash) GameData.ApplyNoFlash();
                        Aim.Tick(_cfg);

                        if ((tick % 3) == 0) SafeInvalidate();
                    }
                    catch (Exception ex) { Log.Line("loop: " + ex.Message); }
                    Thread.Sleep(5);
                }
            }
            finally { Native.timeEndPeriod(1); }
        }

        private void SafeInvalidate()
        {
            if (_closing || !IsHandleCreated || IsDisposed) return;
            try { Invalidate(); } catch { }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(KeyColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_closing) return;
            try
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.None;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                GameData.Drawn = 0;
                Track[] players = GameData.Snapshot;

                if (GameData.InGame && _cfg.WallEnabled && GameData.MatrixOk)
                    DrawPlayers(g, players);

                if (_cfg.FovCircle && _cfg.AimEnabled && GameData.InGame)
                    DrawFov(g);

                DrawPanel(g, players);
            }
            catch (Exception ex)
            {
                _paintFailures++;
                if (_paintFailures < 40) Log.Line("paint: " + ex.Message);
            }
        }

        private void PollKeys()
        {
            Key(_cfg.HideKey, delegate { _cfg.PanelHidden = !_cfg.PanelHidden; Save(); });
            Key(_cfg.WallKey, delegate { _cfg.WallEnabled = !_cfg.WallEnabled; Save(); });
            Key(_cfg.AimKey, delegate { _cfg.AimEnabled = !_cfg.AimEnabled; Save(); });
            Key(_cfg.RadarKey, delegate { _cfg.Radar = !_cfg.Radar; Save(); });
            Key(_cfg.NoFlashKey, delegate { _cfg.NoFlash = !_cfg.NoFlash; Save(); });
            Key(_cfg.EndKey, CloseApp);

            Key(0x79, delegate { _cfg.TeamCheck = !_cfg.TeamCheck; Save(); });

            Key(0x2D, delegate { _cfg.BindSlot = 1; });
            Key(0x2E, delegate { _cfg.BindSlot = 2; });

            Key(0x24, delegate { _cfg.PanelTop = Math.Max(0, _cfg.PanelTop - 12); Save(); });
            Key(0x23, delegate { _cfg.PanelTop += 12; Save(); });
            Key(0x25, delegate { _cfg.PanelLeft = Math.Max(0, _cfg.PanelLeft - 12); Save(); });
            Key(0x27, delegate { _cfg.PanelLeft += 12; Save(); });

            Key(0x21, delegate { Report.WriteDump(_cfg, _dumpPath); });
            Key(0x22, delegate { Report.HexDump(_hexPath); });

            if (_cfg.BindSlot != 0) CaptureBind();
        }

        private void CaptureBind()
        {
            for (int key = 0x08; key <= 0xFE; key++)
            {
                if (key == 0x2D || key == 0x2E) continue;
                if (_lastKey[key] != 0) continue;
                if (!Native.KeyDown(key)) continue;

                if (_cfg.BindSlot == 1) _cfg.WallKey = key;
                else _cfg.AimHoldKey = key;

                _cfg.BindSlot = 0;
                Save();
                return;
            }
        }

        private void CloseApp()
        {
            try
            {
                if (IsHandleCreated) BeginInvoke(new Action(Close));
            }
            catch { }
        }

        private void Key(int key, Action action)
        {
            bool down = Native.KeyDown(key);
            bool was = _lastKey[key] != 0;
            _lastKey[key] = down ? 1 : 0;
            if (down && !was) action();
        }

        private void Save()
        {
            try { _cfg.Save(_configPath); } catch { }
        }

        private bool WorldToScreen(Vec3 world, float[] m, out PointF screen)
        {
            screen = PointF.Empty;

            float x = m[0] * world.X + m[1] * world.Y + m[2] * world.Z + m[3];
            float y = m[4] * world.X + m[5] * world.Y + m[6] * world.Z + m[7];
            float w = m[12] * world.X + m[13] * world.Y + m[14] * world.Z + m[15];

            if (w < 0.001f) return false;

            screen.X = (Width / 2f) + (x / w) * (Width / 2f);
            screen.Y = (Height / 2f) - (y / w) * (Height / 2f);

            return screen.X > -4000 && screen.X < Width + 4000 &&
                   screen.Y > -4000 && screen.Y < Height + 4000;
        }

        private static string Meters(float units)
        {
            int meters = (int)Math.Round(units / UnitsPerMeter);
            if (meters < 1) return "<1m";
            return meters + "m";
        }

        private void DrawPlayers(Graphics g, Track[] players)
        {
            float[] m = GameData.MatrixCopy();
            bool filter = _cfg.TeamCheck && GameData.TeamFilter;
            bool useDistance = _cfg.DrawDistance > 0f && GameData.LocalOrigin.Valid;

            for (int i = 0; i < players.Length; i++)
            {
                Track player = players[i];
                if (player.Pawn == GameData.LocalPawn) continue;

                // A corpse keeps its pawn in the list for seconds. Track it, don't draw it.
                if (player.Health <= 0 || player.Life != 0) continue;

                bool mate = GameData.LocalTeam >= 2 && player.Team == GameData.LocalTeam;
                if (filter && mate) continue;
                if (useDistance && player.Distance > _cfg.DrawDistance) continue;

                PointF head, feet;
                if (!WorldToScreen(player.Head, m, out head)) continue;
                if (!WorldToScreen(player.Origin, m, out feet)) continue;

                float height = feet.Y - head.Y;
                if (height < 6f) height = 6f;
                float width = height / 2.4f;
                float left = head.X - width / 2f;

                GameData.Drawn++;

                int alpha = player.Dormant ? 130 : 255;
                Color box = mate ? Color.FromArgb(90, 170, 255) : Color.FromArgb(40, 235, 90);

                g.DrawRectangle(GetPen(alpha, box.R, box.G, box.B, 1.4f), left, head.Y, width, height);

                float ratio = Math.Min(1f, Math.Max(0f, player.Health / 100f));
                g.FillRectangle(Brush(alpha, 18, 18, 22), left - 6, head.Y, 3, height);
                g.FillRectangle(Brush(alpha, 60, 220, 80), left - 6, head.Y + height * (1f - ratio), 3, height * ratio);

                if (_cfg.EspName && player.Name.Length > 0)
                    g.DrawString(player.Name, _fontSmall, Brush(alpha, 225, 228, 235), left, head.Y - 12);

                if (_cfg.EspDistance)
                    g.DrawString(Meters(player.Distance), _fontSmall,
                        Brush(alpha, 200, 205, 215), left, feet.Y + 2);
            }
        }

        private void DrawFov(Graphics g)
        {
            float radius = (float)Math.Tan(_cfg.AimFov * Math.PI / 180.0) * (Height / 2f) / 0.9f;
            if (radius < 4) return;

            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawEllipse(GetPen(120, 255, 255, 255, 1f),
                Width / 2f - radius, Height / 2f - radius, radius * 2, radius * 2);
            g.SmoothingMode = prev;
        }

        private void DrawPanel(Graphics g, Track[] players)
        {
            int left = _cfg.PanelLeft;
            int top = _cfg.PanelTop;

            if (_cfg.PanelHidden)
            {
                using (GraphicsPath chip = Rounded(new Rectangle(left, top, 62, 17), 4))
                {
                    g.FillPath(Brush(255, 10, 12, 16), chip);
                    g.DrawPath(GetPen(255, 90, 200, 140, 1f), chip);
                }
                g.DrawString("GTH", _fontBold, Brush(255, 120, 220, 160), left + 6, top + 2);
                g.DrawString(Dot(_cfg.WallEnabled) + Dot(_cfg.AimEnabled),
                    _fontSmall, Brush(255, 200, 210, 220), left + 42, top + 4);
                return;
            }

            string[] lines = BuildLines(players);
            int width = 250;
            int height = 20 + lines.Length * 13;

            using (GraphicsPath path = Rounded(new Rectangle(left, top, width, height), 5))
            {
                g.FillPath(Brush(235, 10, 12, 16), path);
                g.DrawPath(GetPen(255, 90, 200, 140, 1f), path);
            }

            g.DrawString("GabeTaoHax", _fontBold, Brush(255, 120, 220, 160), left + 7, top + 3);

            int y = top + 18;
            for (int i = 0; i < lines.Length; i++)
            {
                g.DrawString(lines[i], _fontSmall, Brush(255, 210, 215, 225), left + 7, y);
                y += 13;
            }
        }

        private static string Dot(bool value) { return value ? "o" : "-"; }

        private int EnemyCount(Track[] players)
        {
            int count = 0;
            for (int i = 0; i < players.Length; i++)
                if (GameData.LocalTeam >= 2 && players[i].Team != GameData.LocalTeam) count++;
            return count;
        }

        private int MateCount(Track[] players)
        {
            int count = 0;
            for (int i = 0; i < players.Length; i++)
                if (players[i].Team == GameData.LocalTeam) count++;
            return count;
        }

        private string[] BuildLines(Track[] players)
        {
            List<string> list = new List<string>();
            list.Add("WALLHACK " + KeyName(_cfg.WallKey) + " " + On(_cfg.WallEnabled));
            list.Add("AIMHACK  " + KeyName(_cfg.AimKey) + " " + On(_cfg.AimEnabled));
            list.Add("AIMHOLD  " + KeyName(_cfg.AimHoldKey));
            list.Add("RADAR    " + KeyName(_cfg.RadarKey) + " " + On(_cfg.Radar));
            list.Add("NOFLASH  " + KeyName(_cfg.NoFlashKey) + " " + On(_cfg.NoFlash));
            list.Add("TEAMCHK  " + KeyName(0x79) + " " + On(_cfg.TeamCheck));
            list.Add("HIDE     " + KeyName(_cfg.HideKey));
            list.Add("END      " + KeyName(_cfg.EndKey));
            list.Add("p" + players.Length + " e" + EnemyCount(players) + " m" + MateCount(players) + " on" + GameData.Drawn);
            list.Add("status " + GameData.Status);
            list.Add("scan " + GameData.ScanInfo);
            list.Add("aim " + Aim.LastReason);
            if (_cfg.BindSlot != 0) list.Add("PRESS " + (_cfg.BindSlot == 1 ? "WALL" : "AIMHOLD"));
            return list.ToArray();
        }

        private static string On(bool value) { return value ? "ON" : "OFF"; }

        private static string KeyName(int key)
        {
            if (key == 0x01) return "LMB";
            if (key == 0x02) return "RMB";
            if (key == 0x04) return "MMB";
            if (key == 0x20) return "SPACE";
            if (key == 0x10) return "SHIFT";
            if (key == 0x11) return "CTRL";
            if (key == 0x2D) return "INS";
            if (key == 0x2E) return "DEL";
            if (key >= 0x70 && key <= 0x7B) return "F" + (key - 0x6F);
            if (key >= 0x30 && key <= 0x39) return ((char)key).ToString();
            if (key >= 0x41 && key <= 0x5A) return ((char)key).ToString();
            return "0x" + key.ToString("X");
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _closing = true;
            _running = false;
            try { if (_thread != null) _thread.Join(400); } catch { }
            _cfg.Save(_configPath);
            Targets.Save();
            GameData.Detach();
            base.OnFormClosing(e);
        }
    }
}