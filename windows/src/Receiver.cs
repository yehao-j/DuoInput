// 被控方：Mac 控制笔记本时，在本机注入
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DuoInput
{
    public static class Receiver
    {
        static readonly object g = new object();
        static Screens sc;
        static double vx, vy;
        static readonly HashSet<uint> heldKeys = new HashSet<uint>();
        static readonly HashSet<int> heldButtons = new HashSet<int>();
        static double wheelAccV, wheelAccH, outAcc;
        static int outAccTick;
        static int enterGen;
        public static int EnterGen { get { lock (g) return enterGen; } }
        public static StreamWriter InjectLog;  // 调试：注入记录

        static void L(string s) { StreamWriter w = InjectLog; if (w != null) lock (w) { w.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + s); w.Flush(); } }

        public static bool Active { get { return Peer.Mode == Mode.Controlled; } }

        public static void OnEnter(float pos, uint mods)
        {
            lock (g)
            {
                if (Peer.Mode == Mode.Remote) Controller.ForceLocal("对方进入了本机");
                sc = Screens.Load();
                Side side = Settings.Current.PeerSide;
                POINT p = sc.EntryPoint(side, pos, 24);
                vx = p.X; vy = p.Y; outAcc = 0;
                ReleaseAllLocked();
                Peer.Mode = Mode.Controlled;
                enterGen++;
                Controller.ResetTakeover();
                List<INPUT> l = new List<INPUT>(); l.Add(Inject.MoveAbs(p.X, p.Y));
                for (int i = 0; i < 8; i++)
                    if ((mods & (1u << i)) != 0) { uint u = KeyMap.KB | (uint)(0xE0 + i); INPUT k; if (Inject.KeyInput(u, false, out k)) { l.Add(k); heldKeys.Add(u); } }
                Inject.Send(l);
                L("ENTER " + pos.ToString("0.000") + " mods=" + mods.ToString("x2") + " → " + p.X + "," + p.Y);
            }
            Log.I("被 Mac 控制（进入位置 " + pos.ToString("0.00") + "）");
            Clip.OnBecameActive();
            Tray.Refresh();
        }

        public static void OnMove(float dx, float dy)
        {
            lock (g)
            {
                if (Peer.Mode != Mode.Controlled || sc == null) return;
                double scale = sc.ScaleAt((int)vx, (int)vy) * Settings.Current.mouseSpeed;
                double nx = vx + dx * scale, ny = vy + dy * scale;
                POINT c = sc.Clamp(nx, ny);
                Side side = Settings.Current.PeerSide;
                double outStep = 0;
                switch (side)
                {
                    case Side.Right: outStep = (nx - c.X); break;
                    case Side.Left: outStep = (c.X - nx); break;
                    case Side.Bottom: outStep = (ny - c.Y); break;
                    case Side.Top: outStep = (c.Y - ny); break;
                }
                int now = Environment.TickCount;
                if (unchecked(now - outAccTick) > 400) outAcc = 0;
                if (outStep > 0 && heldButtons.Count == 0 && sc.AtOuterEdge(c.X, c.Y, side, 0))
                {
                    outAccTick = now;
                    outAcc += outStep;
                }
                else if (outStep < 0) outAcc = 0;
                // 贴边后仍需持续向外推 60px 才退回对方，避免刚进来或微调光标时弹回
                if (outAcc > 60)
                {
                    outAcc = 0;
                    float pos = sc.PosOnEdge(c.X, c.Y, side);
                    ReleaseAllLocked();
                    Peer.Mode = Mode.Local;
                    Peer.Out.Add(Msg.RETURN, new W().F32(pos).Done());
                    L("RETURN " + pos.ToString("0.000"));
                    Log.I("光标回到 Mac（" + pos.ToString("0.00") + "）");
                    Tray.Refresh();
                    return;
                }
                bool clamped = Math.Abs(nx - c.X) > 0.5 || Math.Abs(ny - c.Y) > 0.5;
                vx = clamped ? c.X : nx; vy = clamped ? c.Y : ny;
                int tx = (int)Math.Round(vx), ty = (int)Math.Round(vy);
                Inject.Send(Inject.MoveAbs(tx, ty));
                L("MOVE " + dx.ToString("0.##") + "," + dy.ToString("0.##") + " → " + tx + "," + ty);
            }
        }

        static uint ButtonFlag(int btn, bool down, out uint data)
        {
            data = 0;
            switch (btn)
            {
                case 1: return down ? Native.MOUSEEVENTF_LEFTDOWN : Native.MOUSEEVENTF_LEFTUP;
                case 2: return down ? Native.MOUSEEVENTF_RIGHTDOWN : Native.MOUSEEVENTF_RIGHTUP;
                case 3: return down ? Native.MOUSEEVENTF_MIDDLEDOWN : Native.MOUSEEVENTF_MIDDLEUP;
                case 4: data = 1; return down ? Native.MOUSEEVENTF_XDOWN : Native.MOUSEEVENTF_XUP;
                case 5: data = 2; return down ? Native.MOUSEEVENTF_XDOWN : Native.MOUSEEVENTF_XUP;
            }
            return 0;
        }

        public static void OnButton(int btn, bool down)
        {
            lock (g)
            {
                if (Peer.Mode != Mode.Controlled) return;
                uint data; uint f = ButtonFlag(btn, down, out data); if (f == 0) return;
                if (down) heldButtons.Add(btn); else heldButtons.Remove(btn);
                Inject.Send(Inject.Mouse(0, 0, data, f));
                L("BUTTON " + btn + " " + (down ? "down" : "up"));
            }
        }

        public static void OnWheel(int dy, int dx, byte flags)
        {
            lock (g)
            {
                if (Peer.Mode != Mode.Controlled) return;
                Settings s = Settings.Current;
                wheelAccV += dy * s.scrollSpeed * (s.invertScrollV ? -1 : 1);
                wheelAccH += dx * s.scrollSpeed * (s.invertScrollH ? -1 : 1);
                List<INPUT> l = new List<INPUT>();
                int v = (int)wheelAccV, h = (int)wheelAccH;
                if (v != 0) { l.Add(Inject.Mouse(0, 0, unchecked((uint)v), Native.MOUSEEVENTF_WHEEL)); wheelAccV -= v; }
                if (h != 0) { l.Add(Inject.Mouse(0, 0, unchecked((uint)h), Native.MOUSEEVENTF_HWHEEL)); wheelAccH -= h; }
                if (l.Count > 0) Inject.Send(l);
                L("WHEEL " + dy + "," + dx + " f=" + flags);
            }
        }

        public static void OnKey(uint usage, bool down, bool repeat)
        {
            lock (g)
            {
                if (Peer.Mode != Mode.Controlled) return;
                INPUT k;
                if (!Inject.KeyInput(usage, !down, out k)) { L("KEY ? " + usage.ToString("x6")); return; }
                if (down) heldKeys.Add(usage); else heldKeys.Remove(usage);
                Inject.Send(k);
                L("KEY " + usage.ToString("x6") + " " + (down ? (repeat ? "repeat" : "down") : "up"));
            }
        }

        public static void OnKeySync(List<uint> pressed)
        {
            lock (g)
            {
                if (Peer.Mode != Mode.Controlled) return;
                List<INPUT> l = new List<INPUT>();
                foreach (uint u in new List<uint>(heldKeys))
                    if (!pressed.Contains(u)) { INPUT k; if (Inject.KeyInput(u, true, out k)) l.Add(k); heldKeys.Remove(u); L("KEYSYNC 松开 " + u.ToString("x6")); }
                if (l.Count > 0) Inject.Send(l);
            }
        }

        public static void OnLeave()
        {
            lock (g) { enterGen++; ReleaseAllLocked(); if (Peer.Mode == Mode.Controlled) Peer.Mode = Mode.Local; L("LEAVE"); }
            Tray.Refresh();
        }

        /// 本机有人摸了真实键鼠；gen 用于丢弃进入前已排队、晚于本次 ENTER 执行的旧任务
        public static void Takeover(int gen, string why)
        {
            lock (g)
            {
                if (Peer.Mode != Mode.Controlled || gen != enterGen) return;
                ReleaseAllLocked(); Peer.Mode = Mode.Local;
                enterGen++;
                Peer.Out.Add(Msg.TAKEOVER, null);
                L("TAKEOVER " + why);
            }
            Log.I("本机有人操作，收回控制（" + why + "）");
            Tray.Refresh();
        }

        public static void OnDisconnected()
        {
            lock (g) { enterGen++; ReleaseAllLocked(); if (Peer.Mode == Mode.Controlled) Peer.Mode = Mode.Local; }
        }

        public static void ReleaseAll() { lock (g) ReleaseAllLocked(); }

        static void ReleaseAllLocked()
        {
            List<INPUT> l = new List<INPUT>();
            foreach (uint u in heldKeys) { INPUT k; if (Inject.KeyInput(u, true, out k)) l.Add(k); }
            foreach (int b in heldButtons) { uint data; uint f = ButtonFlag(b, false, out data); if (f != 0) l.Add(Inject.Mouse(0, 0, data, f)); }
            heldKeys.Clear(); heldButtons.Clear(); wheelAccV = wheelAccH = 0;
            if (l.Count > 0) { Inject.Send(l); L("RELEASE " + l.Count); }
        }

        public static string Status() { lock (g) return "held=" + heldKeys.Count + "/" + heldButtons.Count + " pos=" + (int)vx + "," + (int)vy; }
    }
}
