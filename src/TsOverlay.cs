// TS Overlay: shows who is in your TeamSpeak 3 channel and who is talking.
// Copyright (C) 2026 thomas673. Licensed under the GNU GPL v3, see LICENSE.
// Uses the ClientQuery plugin that ships with TS3 (127.0.0.1:25639); the API key is
// read from %APPDATA%\TS3Client\clientquery.ini, so no setup is needed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("TS Overlay")]
[assembly: AssemblyProduct("TS Overlay")]
[assembly: AssemblyDescription("Overlay that shows who is in your TeamSpeak 3 channel and who is talking.")]
[assembly: AssemblyCompany("thomas673")]
[assembly: AssemblyCopyright("© 2026 thomas673")]
[assembly: AssemblyVersion("1.7.1.0")]
[assembly: AssemblyFileVersion("1.7.1.0")]

namespace TsOverlay
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            if (args.Length == 2 && args[0] == "--make-icon") { Art.SaveIcon(args[1]); return; }
            if (args.Length == 2 && args[0] == "--icon-preview") { Art.SavePreview(args[1]); return; }
            if (args.Length >= 2 && args[0] == "--demo") { RenderDemo(args[1], args.Length > 2 ? int.Parse(args[2]) : 195); return; }
            if (args.Length == 2 && args[0] == "--settings-test")
            {
                Application.EnableVisualStyles();
                using (var dlg = new SettingsForm(null, new Settings()))
                {
                    dlg.Show();
                    Application.DoEvents();
                    using (var bmp = new Bitmap(dlg.Width, dlg.Height))
                    {
                        dlg.DrawToBitmap(bmp, new Rectangle(0, 0, dlg.Width, dlg.Height));
                        bmp.Save(args[1], ImageFormat.Png);
                    }
                }
                return;
            }
            if (args.Length == 2 && args[0] == "--picker-test")
            {
                var client = new TsClient();
                List<ChannelInfo> channels = null;
                client.ChannelsLoaded += l => { channels = l; };
                client.Start();
                Thread.Sleep(1500);
                client.RequestChannels();
                for (int i = 0; i < 30 && channels == null; i++) Thread.Sleep(100);
                client.Stop();
                if (channels == null) return;
                Application.EnableVisualStyles();
                using (var dlg = new ChannelPicker(channels, new List<string>()))
                {
                    dlg.Show();
                    Application.DoEvents();
                    using (var bmp = new Bitmap(dlg.Width, dlg.Height))
                    {
                        dlg.DrawToBitmap(bmp, new Rectangle(0, 0, dlg.Width, dlg.Height));
                        bmp.Save(args[1], ImageFormat.Png);
                    }
                }
                return;
            }
            if (args.Length >= 2 && args[0] == "--test")
            {
                var watch = new List<string>();
                for (int i = 2; i < args.Length; i++) watch.Add(args[i]);
                RunTest(args[1], watch);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length == 1 && args[0] == "--uninstall-now") { Installer.UninstallNow(); return; }
            if (args.Length == 1 && args[0] == "--uninstall") { Installer.StartUninstall(); return; }

            // A downloaded copy opens the setup; the installed copy (or --portable) runs the overlay.
            bool portable = args.Length == 1 && args[0] == "--portable";
            if (!portable && !Installer.IsInstalledCopy())
            {
                Application.Run(new SetupForm());
                return;
            }

            bool created;
            using (var mutex = new Mutex(true, "Local\\TsOverlay", out created))
            {
                if (!created)
                {
                    MessageBox.Show("TS Overlay is already running.\nLook for the headset icon in your system tray.",
                        "TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.Run(new OverlayForm());
            }
        }

        // Connects for a few seconds, renders the overlay to a PNG and writes the state next to it.
        // Renders the overlay and a watched channel with made-up people (for the README screenshots).
        static void RenderDemo(string png, int opacity)
        {
            var cfg = new Settings { Opacity = opacity };
            float dpi = Renderer.DpiScale(), pulse = 0.35f;
            var until = DateTime.Now.AddMinutes(1);
            var snap = new Snapshot { Channel = "Squad" };
            snap.Members.Add(new Member { Clid = 1, Name = "Alex", TalkPower = 75, Talking = true });
            snap.Members.Add(new Member { Clid = 2, Name = "Jordan", TalkPower = 50, MicMuted = true });
            snap.Members.Add(new Member { Clid = 3, Name = "Robin", TalkPower = 50, Away = true, SoundMuted = true });
            snap.Members.Add(new Member { Clid = 4, Name = "Sam", TalkPower = 50 });
            snap.Members.Add(new Member { Clid = 5, Name = "You", TalkPower = 50, IsMe = true });
            snap.Whisperers.Add(new Member { Clid = 6, Name = "Dispatch", Talking = true, Whisper = true });
            var levels = new Dictionary<int, float> { { 1, 1f }, { 6, 1f } };
            var notes = new List<NoticeItem> { new NoticeItem { Text = "Casey", Joined = true, Until = until } };
            var msgs = new List<MessageItem> { new MessageItem { Kind = MessageItem.Poke, From = "Morgan", Text = "Briefing in 5 minutes!", Until = until } };

            var watch = new Snapshot { Channel = "Dispatch" };
            watch.Members.Add(new Member { Clid = 7, Name = "Morgan", TalkPower = 75 });
            watch.Members.Add(new Member { Clid = 8, Name = "Riley", TalkPower = 50 });
            var watchNotes = new List<NoticeItem> { new NoticeItem { Text = "Riley", Joined = true, Until = until } };

            using (var a = Renderer.Render(snap, levels, notes, msgs, cfg, false, dpi, pulse))
            using (var b = Renderer.Render(watch, levels, watchNotes, new List<MessageItem>(), cfg, false, dpi, pulse))
            {
                int gap = (int)(16 * dpi), pad = (int)(20 * dpi);
                using (var sheet = new Bitmap(a.Width + b.Width + gap + pad * 2, Math.Max(a.Height, b.Height) + pad * 2, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(sheet))
                {
                    // A dark "game" backdrop so the semi-transparent overlay reads like it does in-game.
                    using (var bg = new LinearGradientBrush(new Rectangle(0, 0, sheet.Width, sheet.Height),
                        Color.FromArgb(58, 74, 92), Color.FromArgb(28, 34, 44), 60f))
                        g.FillRectangle(bg, 0, 0, sheet.Width, sheet.Height);
                    g.DrawImage(a, pad, pad, a.Width, a.Height);
                    g.DrawImage(b, pad + a.Width + gap, pad, b.Width, b.Height);
                    sheet.Save(png, ImageFormat.Png);
                }
            }
        }

        // With channel names after the PNG path, it renders those as the watched-channels block instead.
        static void RunTest(string png, List<string> watch)
        {
            var client = new TsClient();
            Snapshot last = null;
            client.Changed += s => { last = s; };
            client.SetWatch(watch);
            client.Start();
            Thread.Sleep(3000);
            client.Stop();
            if (last == null) last = new Snapshot { Status = "No data" };
            var cfg = Settings.Load();
            cfg.OnlyTalking = false;
            cfg.HideOffline = false;
            var levels = new Dictionary<int, float>();
            foreach (var m in last.Everyone()) levels[m.Clid] = m.Talking ? 1f : 0f;

            if (watch.Count > 0)
            {
                var report = new StringBuilder("watched=" + last.Watched.Count + "\r\n");
                int i = 0;
                foreach (var g in last.Watched)
                {
                    report.AppendLine(g.Name + " (" + g.Members.Count + ")");
                    var ws = new Snapshot { Channel = g.Name, Members = g.Members };
                    using (var b = Renderer.Render(ws, levels, new List<NoticeItem>(), new List<MessageItem>(), cfg, false, Renderer.DpiScale(), 0.3f))
                        if (b != null) b.Save(png.Replace(".png", "-" + (i++) + ".png"), ImageFormat.Png);
                }
                File.WriteAllText(png + ".txt", report.ToString());
                return;
            }
            last.Whisperers.Add(new Member { Clid = -99, Name = "Dispatch", Talking = true, Whisper = true });
            levels[-99] = 1f;
            var until = DateTime.Now.AddMinutes(1);
            var samples = new List<MessageItem>
            {
                new MessageItem { Kind = MessageItem.Poke, From = "Alex", Text = "Can you come to Dispatch?", Until = until },
                new MessageItem { Kind = MessageItem.Private, From = "Sam", Text = "See you at the station later? I'm at the back entrance.", Until = until },
                new MessageItem { Kind = MessageItem.Channel, From = "Alex", Text = "On my way!", Until = until },
            };
            using (var bmp = Renderer.Render(last, levels, new List<NoticeItem>(), samples, cfg, false, Renderer.DpiScale(), 0.3f))
            {
                if (bmp != null) bmp.Save(png, ImageFormat.Png);
            }
            var sb = new StringBuilder();
            sb.AppendLine("status=" + (last.Status ?? "connected") + " channel=" + last.Channel + " members=" + last.Members.Count);
            foreach (var m in last.Members)
                sb.AppendLine(m.Name + " talking=" + m.Talking + " mic-off=" + m.MicMuted + " sound-off=" + m.SoundMuted + " away=" + m.Away + " me=" + m.IsMe);
            File.WriteAllText(png + ".txt", sb.ToString());
        }
    }

    class Member
    {
        public int Clid;
        public int TalkPower;
        public string Name = "";
        public bool Talking, Whisper, MicMuted, SoundMuted, Away, IsMe;
        public Member Clone() { return (Member)MemberwiseClone(); }
    }

    class Snapshot
    {
        public string Status;            // null = connected to a server
        public bool Problem;             // status needs the user's attention
        public string Server = "";
        public int MyCid = -1;
        public List<WatchGroup> Watched = new List<WatchGroup>();   // extra channels you follow
        public string Channel = "";
        public List<Member> Members = new List<Member>();
        public List<Member> Whisperers = new List<Member>();   // whispering to you from outside your channel

        public IEnumerable<Member> Everyone()
        {
            foreach (var m in Members) yield return m;
            foreach (var m in Whisperers) yield return m;
            foreach (var g in Watched)
                foreach (var m in g.Members) yield return m;
        }
    }

    class WatchGroup
    {
        public int Cid;
        public string Name = "";
        public List<Member> Members = new List<Member>();
    }

    class ChannelInfo
    {
        public int Cid, Pid, Order, Clients, Depth;
        public string Name = "";     // raw TS name (used to remember the channel)
        public string Label = "";    // what we show
        public bool Spacer, Hidden;
    }

    class NoticeItem
    {
        public string Text;
        public bool Joined;
        public int Cid;          // 0 = your own channel, otherwise a watched channel
        public DateTime Until;
    }

    class MessageItem
    {
        public const int Poke = 0, Private = 1, Channel = 2, Server = 3;
        public int Kind;
        public string From = "";
        public string Text = "";
        public DateTime Until;
    }

    class TsError : Exception
    {
        public bool Problem;
        public TsError(string msg, bool problem) : base(msg) { Problem = problem; }
        public TsError(string msg) : this(msg, false) { }
    }

    class Response
    {
        public int Error;
        public List<string> Lines = new List<string>();
        public string First { get { return Lines.Count > 0 ? Lines[0] : ""; } }
    }

    // ---------------------------------------------------------------- ClientQuery

    class TsClient
    {
        public const string NotRunning = "TeamSpeak is not running";

        public event Action<Snapshot> Changed;
        public event Action<string, bool, int> Notice;   // name, joined, channel (0 = your own)
        public event Action<MessageItem> Message;

        volatile bool running = true;
        string myUid = "";
        TcpClient tcp;
        NetworkStream ns;
        readonly List<byte> buf = new List<byte>();
        readonly List<string> pending = new List<string>();
        Dictionary<int, Member> members = new Dictionary<int, Member>();
        readonly Dictionary<int, Member> whisperers = new Dictionary<int, Member>();
        readonly Dictionary<int, DateTime> whisperEnd = new Dictionary<int, DateTime>();
        readonly Dictionary<int, string> nameCache = new Dictionary<int, string>();
        const double WhisperLingerMs = 1500;

        public event Action<List<ChannelInfo>> ChannelsLoaded;
        volatile string[] watchNames = new string[0];
        volatile bool wantChannels;
        List<WatchGroup> watched = new List<WatchGroup>();
        readonly Dictionary<int, Member> watchMembers = new Dictionary<int, Member>();
        readonly HashSet<long> subscribed = new HashSet<long>();

        // Channels are remembered by name, so the same choice works after reconnecting.
        public void SetWatch(IEnumerable<string> names)
        {
            watchNames = new List<string>(names).ToArray();
            dirty = true;
        }

        public void RequestChannels() { wantChannels = true; }
        int handler = 1, myClid = -1, myCid = -1, lastHandler = -1;
        string channel = "", server = "";
        string status = "Looking for TeamSpeak…";
        bool problem, dirty;

        public void Start()
        {
            var t = new Thread(Loop);
            t.IsBackground = true;
            t.Start();
        }

        public void Stop() { running = false; }

        void Loop()
        {
            while (running)
            {
                try { Run(); }
                catch (TsError e) { status = e.Message; problem = e.Problem; }
                catch (Exception) { status = NotRunning; problem = false; }

                // TS3 is open but the port is closed: the ClientQuery plugin is switched off.
                if (status == NotRunning && Ts3Running())
                {
                    status = "Enable ClientQuery in TeamSpeak (Tools → Options → Addons)";
                    problem = true;
                }
                Close();
                members.Clear();
                whisperers.Clear();
                whisperEnd.Clear();
                nameCache.Clear();
                watched = new List<WatchGroup>();
                watchMembers.Clear();
                subscribed.Clear();
                myCid = -1;
                lastHandler = -1;
                channel = "";
                server = "";
                Publish();
                for (int i = 0; i < 30 && running; i++) Thread.Sleep(100);
            }
        }

        static bool Ts3Running()
        {
            try
            {
                return Process.GetProcessesByName("ts3client_win64").Length > 0
                    || Process.GetProcessesByName("ts3client_win32").Length > 0;
            }
            catch { return false; }
        }

        void Close()
        {
            try { if (tcp != null) tcp.Close(); } catch { }
            tcp = null;
            ns = null;
            buf.Clear();
            pending.Clear();
        }

        void Run()
        {
            tcp = new TcpClient();
            var ar = tcp.BeginConnect("127.0.0.1", 25639, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(1500)) throw new TsError(NotRunning);
            tcp.EndConnect(ar);
            ns = tcp.GetStream();

            DateTime until = DateTime.Now.AddSeconds(3);
            while (DateTime.Now < until)
            {
                string l = ReadLine(200);
                if (l != null && l.StartsWith("selected")) break;
            }

            string key = ReadApiKey();
            if (key == null) throw new TsError("ClientQuery API key not found", true);
            if (Exec("auth apikey=" + key).Error != 0) throw new TsError("ClientQuery API key is invalid", true);
            Exec("clientnotifyregister schandlerid=0 event=any");

            Refresh();
            DateTime lastPing = DateTime.Now, lastRefresh = DateTime.Now;
            while (running)
            {
                ProcessPending();
                ExpireWhisperers();
                if (wantChannels)
                {
                    wantChannels = false;
                    var list = LoadChannels();
                    var h = ChannelsLoaded;
                    if (h != null) h(list);
                }
                string line = ReadLine(200);
                if (line != null && line.StartsWith("notify")) HandleEvent(line);
                // Not connected yet: check again every few seconds in case an event was missed.
                if (status != null && (DateTime.Now - lastRefresh).TotalSeconds > 3) dirty = true;
                if (dirty && (DateTime.Now - lastRefresh).TotalMilliseconds > 150)
                {
                    dirty = false;
                    Refresh();
                    lastRefresh = DateTime.Now;
                }
                if ((DateTime.Now - lastPing).TotalSeconds > 60)
                {
                    Exec("whoami");
                    lastPing = DateTime.Now;
                }
            }
        }

        static string ReadApiKey()
        {
            try
            {
                string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TS3Client", "clientquery.ini");
                foreach (var line in File.ReadAllLines(f))
                {
                    var t = line.Trim();
                    if (t.StartsWith("api_key=")) return t.Substring(8).Trim();
                }
            }
            catch { }
            return null;
        }

        string ReadLine(int timeoutMs)
        {
            DateTime end = DateTime.Now.AddMilliseconds(timeoutMs);
            var tmp = new byte[65536];
            while (true)
            {
                int idx = buf.IndexOf((byte)'\n');
                if (idx >= 0)
                {
                    var bytes = buf.GetRange(0, idx).ToArray();
                    buf.RemoveRange(0, idx + 1);
                    string s = Encoding.UTF8.GetString(bytes).Trim('\r', ' ');
                    if (s.Length == 0) continue;
                    return s;
                }
                if (tcp.Client.Available > 0)
                {
                    int n = ns.Read(tmp, 0, Math.Min(tmp.Length, tcp.Client.Available));
                    if (n <= 0) throw new TsError(NotRunning);
                    for (int i = 0; i < n; i++) buf.Add(tmp[i]);
                    continue;
                }
                if (tcp.Client.Poll(0, SelectMode.SelectRead) && tcp.Client.Available == 0)
                    throw new TsError(NotRunning);
                if (DateTime.Now >= end) return null;
                Thread.Sleep(15);
            }
        }

        Response Exec(string cmd)
        {
            var b = Encoding.UTF8.GetBytes(cmd + "\n");
            ns.Write(b, 0, b.Length);
            var r = new Response();
            while (true)
            {
                string l = ReadLine(5000);
                if (l == null) throw new TsError("TeamSpeak is not responding");
                if (l.StartsWith("notify")) { pending.Add(l); continue; }
                if (l.StartsWith("error "))
                {
                    int.TryParse(Get(ParseParams(l.Substring(6)), "id"), out r.Error);
                    return r;
                }
                r.Lines.Add(l);
            }
        }

        void ProcessPending()
        {
            if (pending.Count == 0) return;
            var list = new List<string>(pending);
            pending.Clear();
            foreach (var l in list) HandleEvent(l);
        }

        void HandleEvent(string line)
        {
            int sp = line.IndexOf(' ');
            string name = sp < 0 ? line : line.Substring(0, sp);
            if (name == "notifyclientpoke" || name == "notifytextmessage")
            {
                var p = ParseParams(sp < 0 ? "" : line.Substring(sp + 1));
                if (myUid.Length > 0 && Get(p, "invokeruid") == myUid) return;   // our own messages
                int kind = name == "notifyclientpoke" ? MessageItem.Poke
                    : Math.Max(MessageItem.Private, Math.Min(MessageItem.Server, ToInt(Get(p, "targetmode"))));
                var h = Message;
                if (h != null) h(new MessageItem { Kind = kind, From = Get(p, "invokername"), Text = StripBbCode(Get(p, "msg")) });
                return;
            }
            if (name == "notifytalkstatuschange")
            {
                var p = ParseParams(line.Substring(sp + 1));
                if (ToInt(Get(p, "schandlerid")) != handler) return;
                int clid = ToInt(Get(p, "clid"));
                bool talking = Get(p, "status") == "1";
                bool whisper = talking && Get(p, "isreceivedwhisper") == "1";
                Member m;
                if (members.TryGetValue(clid, out m) || watchMembers.TryGetValue(clid, out m))
                {
                    if (m.Talking != talking || m.Whisper != whisper)
                    {
                        m.Talking = talking;
                        m.Whisper = whisper;
                        Publish();
                    }
                    return;
                }

                // Someone outside your channel whispering to you (radio, dispatch, whisper lists).
                Member w;
                if (!whisperers.TryGetValue(clid, out w))
                {
                    if (!whisper) return;
                    w = new Member { Clid = clid, Name = LookupName(clid), Whisper = true };
                    whisperers[clid] = w;
                }
                w.Talking = talking;
                if (talking) whisperEnd.Remove(clid);
                else whisperEnd[clid] = DateTime.Now;
                Publish();
                return;
            }
            switch (name)
            {
                case "notifyclientmoved":
                case "notifycliententerview":
                case "notifyclientleftview":
                case "notifyclientupdated":
                case "notifycurrentserverconnectionchanged":
                case "notifyconnectstatuschange":
                case "notifychanneledited":
                case "notifyserveredited":
                    dirty = true;
                    break;
            }
        }

        int FindConnectedHandler()
        {
            var r = Exec("serverconnectionhandlerlist");
            if (r.Error != 0) return 0;
            foreach (var e in ParseList(r.First))
            {
                int id = ToInt(Get(e, "schandlerid"));
                if (id <= 0 || id == handler) continue;
                if (Exec("use schandlerid=" + id).Error == 0 && Exec("whoami").Error == 0) return id;
            }
            return 0;
        }

        void Refresh()
        {
            int h = ToInt(Get(ParseParams(Exec("currentschandlerid").First), "schandlerid"));
            if (h > 0) handler = h;
            Exec("use schandlerid=" + handler);

            var r = Exec("whoami");
            if (r.Error != 0)
            {
                // The selected tab isn't connected: fall back to a tab that is.
                int alt = FindConnectedHandler();
                if (alt > 0)
                {
                    handler = alt;
                    Exec("use schandlerid=" + handler);
                    r = Exec("whoami");
                }
            }
            if (r.Error != 0)
            {
                members.Clear();
                myCid = -1;
                lastHandler = -1;
                channel = "";
                server = "";
                status = "Not connected to a server";
                problem = false;
                Publish();
                return;
            }
            var w = ParseParams(r.First);
            myClid = ToInt(Get(w, "clid"));
            int cid = ToInt(Get(w, "cid"));

            r = Exec("clientvariable clid=" + myClid + " client_unique_identifier");
            if (r.Error == 0) myUid = Get(ParseParams(r.First), "client_unique_identifier");

            r = Exec("channelvariable cid=" + cid + " channel_name");
            string chName = r.Error == 0 ? Get(ParseParams(r.First), "channel_name") : "";
            r = Exec("servervariable virtualserver_name");
            string svName = r.Error == 0 ? Get(ParseParams(r.First), "virtualserver_name") : "";

            var fresh = LoadMembers(cid, members);
            RefreshWatched(cid);

            if (cid == myCid && handler == lastHandler && Notice != null)
            {
                foreach (var m in fresh.Values)
                    if (!m.IsMe && !members.ContainsKey(m.Clid)) Notice(m.Name, true, 0);
                foreach (var m in members.Values)
                    if (!m.IsMe && !fresh.ContainsKey(m.Clid)) Notice(m.Name, false, 0);
            }

            members = fresh;
            foreach (var id in new List<int>(whisperers.Keys))
                if (members.ContainsKey(id)) { whisperers.Remove(id); whisperEnd.Remove(id); }
            myCid = cid;
            lastHandler = handler;
            channel = chName;
            server = svName;
            status = null;
            problem = false;
            Publish();
        }

        Dictionary<int, Member> LoadMembers(int cid, Dictionary<int, Member> previous)
        {
            var r = Exec("channelclientlist cid=" + cid + " -voice -away");
            var fresh = new Dictionary<int, Member>();
            if (r.Error != 0) return fresh;
            foreach (var e in ParseList(r.First))
            {
                if (Get(e, "client_type") == "1") continue;
                var m = new Member();
                m.Clid = ToInt(Get(e, "clid"));
                m.Name = Get(e, "client_nickname");
                m.TalkPower = ToInt(Get(e, "client_talk_power"));
                m.Talking = Get(e, "client_flag_talking") == "1";
                m.MicMuted = Get(e, "client_input_muted") == "1" || Get(e, "client_input_hardware") == "0";
                m.SoundMuted = Get(e, "client_output_muted") == "1" || Get(e, "client_output_hardware") == "0";
                m.Away = Get(e, "client_away") == "1";
                m.IsMe = m.Clid == myClid;
                Member old;
                if (previous.TryGetValue(m.Clid, out old) && old.Talking == m.Talking) m.Whisper = old.Whisper;
                fresh[m.Clid] = m;
            }
            return fresh;
        }

        // Looks up the followed channels by name and loads who is in them (skipping your own channel).
        void RefreshWatched(int myChannel)
        {
            var names = watchNames;
            var groups = new List<WatchGroup>();
            var previous = new Dictionary<int, Member>(watchMembers);
            watchMembers.Clear();
            if (names.Length > 0)
            {
                var channels = LoadChannels();
                foreach (var name in names)
                {
                    ChannelInfo ch = channels.Find(c => c.Name == name);
                    if (ch == null || ch.Cid == myChannel) continue;
                    // TS only sends who's in a channel for subscribed channels.
                    if (subscribed.Add(handler * 1000000L + ch.Cid)) Exec("channelsubscribe cid=" + ch.Cid);
                    var g = new WatchGroup { Cid = ch.Cid, Name = ch.Label };
                    foreach (var m in LoadMembers(ch.Cid, previous).Values)
                    {
                        g.Members.Add(m);
                        watchMembers[m.Clid] = m;
                    }
                    groups.Add(g);
                }
            }

            // Join/leave notices per watched channel; only when we already knew that channel,
            // so picking a channel or reconnecting doesn't produce a burst of messages.
            if (Notice != null && handler == lastHandler)
            {
                foreach (var g in groups)
                {
                    WatchGroup old = watched.Find(o => o.Cid == g.Cid);
                    if (old == null) continue;
                    foreach (var m in g.Members)
                        if (!old.Members.Exists(o => o.Clid == m.Clid)) Notice(m.Name, true, g.Cid);
                    foreach (var m in old.Members)
                        if (!g.Members.Exists(n => n.Clid == m.Clid)) Notice(m.Name, false, g.Cid);
                }
            }
            watched = groups;
        }

        static readonly Regex SpacerRx = new Regex(@"^\[[lrc*]?spacer[^\]]*\](.*)$", RegexOptions.IgnoreCase);

        // All channels of the current server, in the same tree order as the TS3 client.
        List<ChannelInfo> LoadChannels()
        {
            var flat = new List<ChannelInfo>();
            var r = Exec("channellist");
            if (r.Error != 0) return flat;
            foreach (var e in ParseList(r.First))
            {
                var c = new ChannelInfo
                {
                    Cid = ToInt(Get(e, "cid")),
                    Pid = Math.Max(0, ToInt(Get(e, "pid"))),
                    Order = Math.Max(0, ToInt(Get(e, "channel_order"))),
                    Clients = Math.Max(0, ToInt(Get(e, "total_clients"))),
                    Name = Get(e, "channel_name"),
                };
                var sm = SpacerRx.Match(c.Name);
                if (sm.Success)
                {
                    c.Spacer = true;
                    c.Label = sm.Groups[1].Value.Trim();
                    // Pure divider lines ("[*spacer]---") are not worth showing.
                    if (c.Label.Trim('-', '_', '.', '=', '*', '~', ' ', '─', '━', '—', '═', '┅', '┄', '•').Length == 0) c.Hidden = true;
                }
                else c.Label = c.Name;
                flat.Add(c);
            }

            var byParent = new Dictionary<int, List<ChannelInfo>>();
            foreach (var c in flat)
            {
                List<ChannelInfo> kids;
                if (!byParent.TryGetValue(c.Pid, out kids)) byParent[c.Pid] = kids = new List<ChannelInfo>();
                kids.Add(c);
            }
            var ordered = new List<ChannelInfo>();
            AddTree(byParent, 0, 0, ordered);
            return ordered.FindAll(c => !c.Hidden);
        }

        // channel_order is the cid of the sibling above (0 = first), so follow that chain.
        static void AddTree(Dictionary<int, List<ChannelInfo>> byParent, int pid, int depth, List<ChannelInfo> into)
        {
            List<ChannelInfo> kids;
            if (!byParent.TryGetValue(pid, out kids)) return;
            var used = new HashSet<int>();
            int prev = 0;
            while (true)
            {
                ChannelInfo next = kids.Find(c => c.Order == prev && !used.Contains(c.Cid));
                if (next == null) break;
                used.Add(next.Cid);
                next.Depth = depth;
                into.Add(next);
                AddTree(byParent, next.Cid, depth + 1, into);
                prev = next.Cid;
            }
            foreach (var c in kids)
            {
                if (used.Contains(c.Cid)) continue;
                c.Depth = depth;
                into.Add(c);
                AddTree(byParent, c.Cid, depth + 1, into);
            }
        }

        string LookupName(int clid)
        {
            string name;
            if (nameCache.TryGetValue(clid, out name)) return name;
            var r = Exec("clientvariable clid=" + clid + " client_nickname");
            name = r.Error == 0 ? Get(ParseParams(r.First), "client_nickname") : "";
            if (name.Length == 0) name = "Someone";
            nameCache[clid] = name;
            return name;
        }

        void ExpireWhisperers()
        {
            if (whisperEnd.Count == 0) return;
            var now = DateTime.Now;
            bool changed = false;
            foreach (var id in new List<int>(whisperEnd.Keys))
            {
                if ((now - whisperEnd[id]).TotalMilliseconds < WhisperLingerMs) continue;
                whisperEnd.Remove(id);
                whisperers.Remove(id);
                changed = true;
            }
            if (changed) Publish();
        }

        void Publish()
        {
            var h = Changed;
            if (h == null) return;
            var s = new Snapshot { Status = status, Problem = problem, Channel = channel, Server = server, MyCid = myCid };
            foreach (var g in watched)
            {
                var copy = new WatchGroup { Cid = g.Cid, Name = g.Name };
                foreach (var m in g.Members) copy.Members.Add(m.Clone());
                copy.Members.Sort(TsOrder);
                s.Watched.Add(copy);
            }
            foreach (var m in members.Values) s.Members.Add(m.Clone());
            s.Members.Sort(TsOrder);
            foreach (var m in whisperers.Values) s.Whisperers.Add(m.Clone());
            s.Whisperers.Sort(TsOrder);
            h(s);
        }

        // Same order as the TS3 client: highest talk power first, then by nickname.
        public static int TsOrder(Member a, Member b)
        {
            if (a.TalkPower != b.TalkPower) return b.TalkPower.CompareTo(a.TalkPower);
            return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        // ---- protocol helpers

        // TS chat uses BBCode ([b], [URL]…); show plain text.
        static string StripBbCode(string s)
        {
            return Regex.Replace(s, @"\[/?[a-zA-Z*]+(=[^\]]*)?\]", "").Trim();
        }

        static int ToInt(string s)
        {
            int v;
            return int.TryParse(s, out v) ? v : -1;
        }

        static string Get(Dictionary<string, string> d, string k)
        {
            string v;
            return d.TryGetValue(k, out v) ? v : "";
        }

        static List<Dictionary<string, string>> ParseList(string line)
        {
            var list = new List<Dictionary<string, string>>();
            if (string.IsNullOrEmpty(line)) return list;
            foreach (var part in line.Split('|')) list.Add(ParseParams(part));
            return list;
        }

        static Dictionary<string, string> ParseParams(string s)
        {
            var d = new Dictionary<string, string>();
            foreach (var tok in s.Split(' '))
            {
                if (tok.Length == 0) continue;
                int i = tok.IndexOf('=');
                if (i < 0) d[tok] = "";
                else d[tok.Substring(0, i)] = Unescape(tok.Substring(i + 1));
            }
            return d;
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n)
                {
                    case 's': sb.Append(' '); break;
                    case 'p': sb.Append('|'); break;
                    case '/': sb.Append('/'); break;
                    case '\\': sb.Append('\\'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'a': case 'b': case 'f': case 'v': break;
                    default: sb.Append(n); break;
                }
            }
            return sb.ToString();
        }
    }

    // ---------------------------------------------------------------- settings

    class Settings
    {
        public int X = -1, Y = -1;
        public int WX = -1, WY = -1;                       // position of the watched-channels block
        public List<string> Watch = new List<string>();    // names of followed channels
        public float Scale = 1f;
        public int Opacity = 195;
        public bool OnlyTalking;
        public bool Notices = true;
        public bool ShowSelf = true;
        public bool HideOffline = true;
        public bool PokeAlerts = true;
        public bool ChatAlerts = true;
        public bool CheckUpdates = true;
        public bool IsNew;

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TS Overlay"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) { s.IsNew = true; return s; }
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "x": int.TryParse(v, out s.X); break;
                        case "y": int.TryParse(v, out s.Y); break;
                        case "wx": int.TryParse(v, out s.WX); break;
                        case "wy": int.TryParse(v, out s.WY); break;
                        case "watch": if (line.Substring(i + 1).Length > 0) s.Watch.Add(line.Substring(i + 1)); break;
                        case "scale": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out s.Scale); break;
                        case "opacity": int.TryParse(v, out s.Opacity); break;
                        case "onlytalking": s.OnlyTalking = v == "1"; break;
                        case "notices": s.Notices = v == "1"; break;
                        case "showself": s.ShowSelf = v == "1"; break;
                        case "hideoffline": s.HideOffline = v == "1"; break;
                        case "pokealerts": s.PokeAlerts = v == "1"; break;
                        case "chatalerts": s.ChatAlerts = v == "1"; break;
                        case "checkupdates": s.CheckUpdates = v == "1"; break;
                    }
                }
                if (s.Scale < 0.5f || s.Scale > 3f) s.Scale = 1f;
                if (s.Opacity < 0 || s.Opacity > 255) s.Opacity = 195;
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = new List<string>
                {
                    "x=" + X,
                    "y=" + Y,
                    "wx=" + WX,
                    "wy=" + WY,
                    "scale=" + Scale.ToString(CultureInfo.InvariantCulture),
                    "opacity=" + Opacity,
                    "onlytalking=" + (OnlyTalking ? "1" : "0"),
                    "notices=" + (Notices ? "1" : "0"),
                    "showself=" + (ShowSelf ? "1" : "0"),
                    "hideoffline=" + (HideOffline ? "1" : "0"),
                    "pokealerts=" + (PokeAlerts ? "1" : "0"),
                    "chatalerts=" + (ChatAlerts ? "1" : "0"),
                    "checkupdates=" + (CheckUpdates ? "1" : "0"),
                };
                foreach (var w in Watch) lines.Add("watch=" + w);
                File.WriteAllLines(FilePath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- drawing

    static class Renderer
    {
        static readonly Color Green = Color.FromArgb(46, 230, 128);
        static readonly Color Purple = Color.FromArgb(185, 125, 255);
        static readonly Color Red = Color.FromArgb(240, 85, 85);
        static readonly Color Amber = Color.FromArgb(240, 180, 60);
        static readonly Color Accent = Color.FromArgb(90, 160, 255);
        static readonly Color Idle = Color.FromArgb(78, 82, 92);
        static readonly Color NameIdle = Color.FromArgb(205, 210, 220);
        static readonly Color NameMe = Color.FromArgb(175, 205, 255);

        public static float DpiScale()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        public static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // With a (nearly) transparent background, text gets a dark outline so it stays readable on any game.
        static bool shadow;
        static float shadowSize = 1f;

        static void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment align)
        {
            using (var sf = new StringFormat(StringFormatFlags.NoWrap))
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.LineAlignment = StringAlignment.Center;
                sf.Alignment = align;
                DrawShadowed(g, s, f, c, r, sf);
            }
        }

        static void DrawShadowed(Graphics g, string s, Font f, Color c, RectangleF r, StringFormat sf)
        {
            if (shadow)
                using (var sb = new SolidBrush(Color.FromArgb((int)(c.A * 0.8f), 0, 0, 0)))
                {
                    float o = shadowSize;
                    g.DrawString(s, f, sb, new RectangleF(r.X - o, r.Y, r.Width, r.Height), sf);
                    g.DrawString(s, f, sb, new RectangleF(r.X + o, r.Y, r.Width, r.Height), sf);
                    g.DrawString(s, f, sb, new RectangleF(r.X, r.Y - o, r.Width, r.Height), sf);
                    g.DrawString(s, f, sb, new RectangleF(r.X, r.Y + o, r.Width, r.Height), sf);
                    g.DrawString(s, f, sb, new RectangleF(r.X + o, r.Y + o, r.Width, r.Height), sf);
                }
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, sf);
        }

        static float Level(Dictionary<int, float> levels, Member m)
        {
            float v;
            return levels.TryGetValue(m.Clid, out v) ? v : (m.Talking ? 1f : 0f);
        }

        // levels: per client 0..1, how strongly they light up (animated by the form).
        // pulse: 0..1 sawtooth for the ring around the talking dot.
        public static Bitmap Render(Snapshot snap, Dictionary<int, float> levels, List<NoticeItem> notices,
                                    List<MessageItem> messages, Settings cfg, bool moveMode, float dpi, float pulse)
        {
            float s = cfg.Scale * dpi;
            bool connected = snap.Status == null;
            bool full = !cfg.OnlyTalking || moveMode;

            if (!connected && cfg.HideOffline && !moveMode && !snap.Problem) return null;

            var rows = new List<Member>();
            foreach (var m in snap.Members)
            {
                if (m.IsMe && !cfg.ShowSelf && !moveMode) continue;
                if (full || Level(levels, m) > 0.01f) rows.Add(m);
            }
            var notes = cfg.Notices ? notices : new List<NoticeItem>();
            var wrows = new List<Member>(snap.Whisperers);
            if (!full && rows.Count == 0 && wrows.Count == 0 && notes.Count == 0 && messages.Count == 0 && connected) return null;

            float pad = 8 * s, rowH = 25 * s, noteH = 19 * s;
            float headerH = full || !connected ? 27 * s : 0;
            float hintH = moveMode ? 20 * s : 0;
            int W = (int)Math.Ceiling(250 * s);

            using (var fHead = new Font("Segoe UI Semibold", 12.5f * s, GraphicsUnit.Pixel))
            using (var fName = new Font("Segoe UI Semibold", 13.5f * s, GraphicsUnit.Pixel))
            using (var fSmall = new Font("Segoe UI", 12f * s, GraphicsUnit.Pixel))
            using (var fIcon = new Font("Segoe MDL2 Assets", 12f * s, GraphicsUnit.Pixel))
            {
                var msgHeights = MeasureMessages(messages, fSmall, W, pad, s);
                float msgH = 0;
                foreach (var h in msgHeights) msgH += h + MsgGap * s;
                if (msgH > 0 && (rows.Count > 0 || notes.Count > 0 || headerH > 0)) msgH += 3 * s;

                float whisperH = wrows.Count > 0 ? WhisperLabelH * s + wrows.Count * rowH : 0;
                int H = (int)Math.Ceiling(pad * 1.5f + headerH + rows.Count * rowH + whisperH + notes.Count * noteH + msgH + hintH);
                var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    Draw(g, snap, levels, rows, wrows, notes, messages, msgHeights, cfg, moveMode, pulse,
                         s, W, H, pad, headerH, rowH, noteH, hintH, connected, fHead, fName, fSmall, fIcon);
                }
                return bmp;
            }
        }

        const float MsgPad = 7f, MsgTitle = 17f, MsgGap = 5f, WhisperLabelH = 19f;

        static List<float> MeasureMessages(List<MessageItem> messages, Font f, int W, float pad, float s)
        {
            var list = new List<float>();
            if (messages.Count == 0) return list;
            float textW = W - pad * 2 - MsgPad * s * 2;
            using (var mb = new Bitmap(1, 1))
            using (var mg = Graphics.FromImage(mb))
            {
                mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float maxText = f.GetHeight(mg) * 3 + 1;
                foreach (var m in messages)
                {
                    float th = m.Text.Length == 0 ? 0 : Math.Min(mg.MeasureString(m.Text, f, (int)textW).Height, maxText) + 2 * s;
                    list.Add(MsgPad * s * 2 + MsgTitle * s + th);
                }
            }
            return list;
        }

        static Color Fade(Color c, float a)
        {
            return Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B);
        }

        static void DrawMessage(Graphics g, MessageItem m, RectangleF r, float a, float s, Font fSmall, Font fIcon)
        {
            Color tone; string glyph, label;
            switch (m.Kind)
            {
                case MessageItem.Poke: tone = Amber; glyph = ""; label = "poked you"; break;
                case MessageItem.Private: tone = Accent; glyph = ""; label = "private"; break;
                case MessageItem.Channel: tone = Color.FromArgb(150, 170, 200); glyph = ""; label = "channel"; break;
                default: tone = Color.FromArgb(150, 155, 165); glyph = ""; label = "server"; break;
            }

            using (var p = RoundRect(r, 7 * s))
            {
                using (var b = new SolidBrush(Fade(Color.FromArgb(m.Kind == MessageItem.Poke ? 46 : 34, tone), a))) g.FillPath(b, p);
                using (var pen = new Pen(Fade(Color.FromArgb(80, tone), a), 1)) g.DrawPath(pen, p);
            }

            float x = r.X + MsgPad * s, y = r.Y + MsgPad * s, th = MsgTitle * s;
            Text(g, glyph, fIcon, Fade(tone, a), new RectangleF(x, y, 16 * s, th), StringAlignment.Near);

            float labelW = g.MeasureString(label, fSmall).Width + 2 * s;
            float nameX = x + 20 * s;
            Text(g, label, fSmall, Fade(Color.FromArgb(150, 155, 165), a), new RectangleF(r.Right - MsgPad * s - labelW, y, labelW, th), StringAlignment.Far);
            using (var fFrom = new Font(fSmall.FontFamily, fSmall.Size, FontStyle.Bold, GraphicsUnit.Pixel))
                Text(g, m.From, fFrom, Fade(Color.White, a), new RectangleF(nameX, y, r.Right - MsgPad * s - labelW - nameX - 4 * s, th), StringAlignment.Near);

            if (m.Text.Length == 0) return;
            var tr = new RectangleF(x, y + th + 2 * s, r.Width - MsgPad * s * 2, r.Bottom - MsgPad * s - (y + th + 2 * s));
            using (var sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisWord;
                DrawShadowed(g, m.Text, fSmall, Fade(Color.FromArgb(225, 229, 236), a), tr, sf);
            }
        }

        static void Draw(Graphics g, Snapshot snap, Dictionary<int, float> levels, List<Member> rows, List<Member> wrows, List<NoticeItem> notes,
                         List<MessageItem> messages, List<float> msgHeights, Settings cfg, bool moveMode, float pulse,
                         float s, int W, int H, float pad, float headerH, float rowH, float noteH, float hintH, bool connected,
                         Font fHead, Font fName, Font fSmall, Font fIcon)
        {
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // While moving it always gets some background, so there is something to grab.
                int bg = moveMode ? Math.Max(cfg.Opacity, 160) : cfg.Opacity;
                shadow = bg < 110;
                shadowSize = Math.Max(1f, s);
                using (var path = RoundRect(new RectangleF(0.5f, 0.5f, W - 1.5f, H - 1.5f), 10 * s))
                {
                    if (bg > 0)
                        using (var b = new SolidBrush(Color.FromArgb(bg, 14, 15, 19))) g.FillPath(b, path);
                    if (moveMode || bg >= 60)
                        using (var pen = new Pen(moveMode ? Color.FromArgb(230, Accent) : Color.FromArgb(45, 255, 255, 255), moveMode ? 2 * s : 1))
                        {
                            if (moveMode) pen.DashStyle = DashStyle.Dash;
                            g.DrawPath(pen, path);
                        }
                }

                float y = pad * 0.75f;
                if (headerH > 0)
                {
                    string title = connected ? (snap.Channel.Length > 0 ? snap.Channel : "Channel") : snap.Status;
                    Color iconColor = connected ? Accent : snap.Problem ? Amber : Idle;
                    Text(g, connected ? "" : snap.Problem ? "" : "", fIcon, iconColor,
                        new RectangleF(pad, y, 16 * s, headerH), StringAlignment.Near);
                    float countW = connected ? 28 * s : 0;
                    Text(g, title, fHead, connected ? Color.FromArgb(220, 225, 235) : Color.FromArgb(175, 180, 190),
                        new RectangleF(pad + 20 * s, y, W - pad * 2 - 20 * s - countW, headerH), StringAlignment.Near);
                    if (connected)
                        Text(g, snap.Members.Count.ToString(), fSmall, Color.FromArgb(130, 135, 145),
                            new RectangleF(W - pad - countW, y, countW, headerH), StringAlignment.Far);
                    y += headerH;
                    if (rows.Count > 0)
                        using (var pen = new Pen(Color.FromArgb(35, 255, 255, 255), 1))
                            g.DrawLine(pen, pad, y - 2 * s, W - pad, y - 2 * s);
                }

                foreach (var m in rows)
                {
                    DrawRow(g, m, Level(levels, m), pulse, y, rowH, W, pad, s, fName, fIcon);
                    y += rowH;
                }

                if (wrows.Count > 0)
                {
                    Text(g, "Whispering to you", fSmall, Purple, new RectangleF(pad, y, W - pad * 2, WhisperLabelH * s), StringAlignment.Near);
                    y += WhisperLabelH * s;
                    foreach (var m in wrows)
                    {
                        DrawRow(g, m, Level(levels, m), pulse, y, rowH, W, pad, s, fName, fIcon);
                        y += rowH;
                    }
                }

                DateTime now = DateTime.Now;
                foreach (var n in notes)
                {
                    double left = (n.Until - now).TotalMilliseconds;
                    int a = left < 800 ? (int)(255 * Math.Max(0, left) / 800) : 255;
                    Color c = n.Joined ? Color.FromArgb(a, 120, 220, 150) : Color.FromArgb(a, 235, 140, 140);
                    string t = (n.Joined ? "→ " : "← ") + n.Text + (n.Joined ? " joined" : " left");
                    Text(g, t, fSmall, c, new RectangleF(pad, y, W - pad * 2, noteH), StringAlignment.Near);
                    y += noteH;
                }

                if (messages.Count > 0 && (rows.Count > 0 || notes.Count > 0 || headerH > 0)) y += 3 * s;
                for (int i = 0; i < messages.Count; i++)
                {
                    var m = messages[i];
                    double left = (m.Until - now).TotalMilliseconds;
                    float a = left < 800 ? (float)(Math.Max(0, left) / 800) : 1f;
                    DrawMessage(g, m, new RectangleF(pad * 0.5f, y, W - pad, msgHeights[i]), a, s, fSmall, fIcon);
                    y += msgHeights[i] + MsgGap * s;
                }

                if (moveMode)
                    Text(g, "Drag me · press Esc to lock", fSmall, Accent, new RectangleF(pad, y, W - pad * 2, hintH), StringAlignment.Near);
            }
        }

        static void DrawRow(Graphics g, Member m, float lv, float pulse, float y, float rowH, int W, float pad,
                            float s, Font fName, Font fIcon)
        {
            Color tone = m.Whisper ? Purple : Green;
            float cy = y + rowH / 2;

            if (lv > 0.01f)
            {
                // Soft gradient behind the row.
                var r = new RectangleF(pad * 0.5f, y + 1.5f * s, W - pad, rowH - 3 * s);
                using (var p = RoundRect(r, 6 * s))
                using (var b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height),
                    Color.FromArgb((int)(75 * lv), tone), Color.FromArgb((int)(8 * lv), tone), 0f))
                    g.FillPath(b, p);
            }

            float d = 8 * s, cx = pad + 7 * s;
            if (lv > 0.01f)
            {
                // Glow plus a ring that pulses outwards while someone talks.
                using (var b = new SolidBrush(Color.FromArgb((int)(70 * lv), tone)))
                    g.FillEllipse(b, cx - d, cy - d, d * 2, d * 2);
                if (m.Talking)
                {
                    float rr = d * (0.6f + 0.9f * pulse);
                    using (var pen = new Pen(Color.FromArgb((int)(170 * (1 - pulse) * lv), tone), 1.5f * s))
                        g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2, rr * 2);
                }
            }
            using (var b = new SolidBrush(Lerp(Idle, tone, lv)))
                g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);

            float ix = W - pad - 14 * s;
            if (m.SoundMuted)
            {
                Text(g, "", fIcon, Red, new RectangleF(ix, cy - 9 * s, 14 * s, 18 * s), StringAlignment.Center);
                ix -= 18 * s;
            }
            if (m.MicMuted)
            {
                Text(g, "", fIcon, Red, new RectangleF(ix, cy - 9 * s, 14 * s, 18 * s), StringAlignment.Center);
                using (var pen = new Pen(Red, 1.6f * s))
                    g.DrawLine(pen, ix + 2 * s, cy + 6 * s, ix + 12 * s, cy - 6 * s);
                ix -= 18 * s;
            }
            if (m.Away)
            {
                Text(g, "", fIcon, Amber, new RectangleF(ix, cy - 9 * s, 14 * s, 18 * s), StringAlignment.Center);
                ix -= 18 * s;
            }

            Color baseName = m.IsMe ? NameMe : NameIdle;
            float nx = pad + 18 * s;
            Text(g, m.Name, fName, Lerp(baseName, Color.White, lv), new RectangleF(nx, y, ix + 14 * s - nx - 4 * s, rowH), StringAlignment.Near);
        }
    }

    static class Art
    {
        // A mini version of the overlay itself: a dark tile with list rows,
        // the top one lit up green like someone who is talking.
        public static Bitmap Draw(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            float S = size;
            bool tiny = size <= 20;
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                var tile = new RectangleF(S * 0.02f, S * 0.02f, S * 0.96f, S * 0.96f);
                using (var p = Renderer.RoundRect(tile, S * 0.23f))
                {
                    using (var b = new LinearGradientBrush(tile, Color.FromArgb(44, 49, 63), Color.FromArgb(17, 19, 25), 90f))
                        g.FillPath(b, p);
                    if (!tiny)
                        using (var pen = new Pen(Color.FromArgb(50, 255, 255, 255), Math.Max(1f, S * 0.012f)))
                            g.DrawPath(pen, p);
                }

                Color green = Color.FromArgb(46, 230, 128);
                Color grey = Color.FromArgb(105, 112, 128);
                float[] rowsY = tiny ? new[] { 0.34f, 0.68f } : new[] { 0.30f, 0.50f, 0.70f };
                float[] barEnd = tiny ? new[] { 0.80f, 0.66f } : new[] { 0.79f, 0.69f, 0.59f };
                float dotX = S * 0.29f, barX = S * 0.43f;
                float barH = S * (tiny ? 0.13f : 0.08f);
                float dotR = S * (tiny ? 0.095f : 0.06f);

                for (int i = 0; i < rowsY.Length; i++)
                {
                    float cy = S * rowsY[i];
                    bool lit = i == 0;
                    if (lit)
                    {
                        // Glow and one ring around the talking dot.
                        float gr = dotR * (tiny ? 1.9f : 1.6f);
                        using (var b = new SolidBrush(Color.FromArgb(75, green)))
                            g.FillEllipse(b, dotX - gr, cy - gr, gr * 2, gr * 2);
                        if (!tiny)
                        {
                            float rr = dotR * 2.15f;
                            using (var pen = new Pen(Color.FromArgb(120, green), S * 0.014f))
                                g.DrawEllipse(pen, dotX - rr, cy - rr, rr * 2, rr * 2);
                        }
                    }
                    using (var b = new SolidBrush(lit ? green : grey))
                        g.FillEllipse(b, dotX - dotR, cy - dotR, dotR * 2, dotR * 2);
                    using (var p = Renderer.RoundRect(new RectangleF(barX, cy - barH / 2, S * barEnd[i] - barX, barH), barH / 2))
                    using (var b = new SolidBrush(lit ? Color.FromArgb(245, 248, 252) : grey))
                        g.FillPath(b, p);
                }
            }
            return bmp;
        }

        public static Icon MakeIcon(int size)
        {
            using (var b = Draw(size)) return Icon.FromHandle(b.GetHicon());
        }

        // Renders all icon sizes side by side, for checking the design.
        public static void SavePreview(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 256 };
            using (var sheet = new Bitmap(256 + 48 + 32 + 24 + 16 + 60, 276, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(243, 243, 243));
                int x = 10;
                foreach (int sz in sizes)
                    using (var b = Draw(sz))
                    {
                        g.DrawImage(b, x, 10, sz, sz);
                        x += sz + 10;
                    }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        // ICO with PNG images (16/32/48/256) for the exe icon.
        public static void SaveIcon(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 256 };
            var pngs = new List<byte[]>();
            foreach (int sz in sizes)
                using (var b = Draw(sz))
                using (var ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0);
                    w.Write((byte)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(pngs[i].Length);
                    w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }
    }

    // ---------------------------------------------------------------- overlay window

    class OverlayForm : Form
    {
        const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
                  WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8, GWL_EXSTYLE = -20,
                  WM_NCHITTEST = 0x84, WM_EXITSIZEMOVE = 0x232, WM_HOTKEY = 0x312, HTCAPTION = 2,
                  MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000, HOTKEY_ID = 1, ESC_ID = 2;

        // How long someone stays lit after they stop talking, and fade speeds (per second).
        const double HoldMs = 900;
        const float FadeIn = 9f, FadeOut = 2.2f;

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "TS Overlay";

        readonly Settings cfg;
        readonly float dpi;
        readonly TsClient client = new TsClient();
        readonly List<NoticeItem> notices = new List<NoticeItem>();
        readonly List<MessageItem> messages = new List<MessageItem>();
        readonly Dictionary<int, float> levels = new Dictionary<int, float>();
        readonly Dictionary<int, DateTime> lastTalk = new Dictionary<int, DateTime>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        Snapshot snap = new Snapshot { Status = "Looking for TeamSpeak…" };
        string lastProblem;
        bool moveMode, hidden, hotkeyOk;
        long lastFrame;
        int tick;
        NotifyIcon tray;
        System.Windows.Forms.Timer timer;
        ToolStripMenuItem miMove, miHide;
        SettingsForm settingsForm;
        WatchWindow watch;
        bool pickerOpen;
        ToolStripMenuItem miUpdate;
        ToolStripSeparator updateSep;
        System.Windows.Forms.Timer updateTimer;
        ReleaseInfo available;
        string notifiedTag;
        bool balloonIsUpdate, updating;

        public OverlayForm()
        {
            cfg = Settings.Load();
            dpi = Renderer.DpiScale();
            Text = "TS Overlay";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(1, 1);
            Location = StartLocation();

            BuildTray();
            client.SetWatch(cfg.Watch);
            client.ChannelsLoaded += list => Ui(() => ShowChannelPicker(list));
            client.Changed += s => Ui(() => OnSnapshot(s));
            client.Notice += (name, joined, cid) => Ui(() =>
            {
                notices.Add(new NoticeItem { Text = name, Joined = joined, Cid = cid, Until = DateTime.Now.AddSeconds(5) });
                // At most 4 per channel card.
                while (notices.FindAll(n => n.Cid == cid).Count > 4) notices.Remove(notices.Find(n => n.Cid == cid));
                Redraw();
            });
            client.Message += msg => Ui(() =>
            {
                bool poke = msg.Kind == MessageItem.Poke;
                if (poke ? !cfg.PokeAlerts : !cfg.ChatAlerts) return;
                msg.Until = DateTime.Now.AddSeconds(poke ? 10 : 7);
                messages.Add(msg);
                while (messages.Count > 4) messages.RemoveAt(0);
                Redraw();
            });

            timer = new System.Windows.Forms.Timer { Interval = 33 };
            timer.Tick += OnTick;
        }

        Point StartLocation()
        {
            if (cfg.X >= 0 && cfg.Y >= 0 && OnScreen(cfg.X, cfg.Y)) return new Point(cfg.X, cfg.Y);
            var wa = Screen.PrimaryScreen.WorkingArea;
            return new Point(wa.Left + 20, wa.Top + 200);
        }

        Point WatchStartLocation()
        {
            if (cfg.WX >= 0 && cfg.WY >= 0 && OnScreen(cfg.WX, cfg.WY)) return new Point(cfg.WX, cfg.WY);
            var wa = Screen.PrimaryScreen.WorkingArea;
            return new Point(wa.Left + 20 + (int)(270 * cfg.Scale * dpi), wa.Top + 200);
        }

        void ShowChannelPicker(List<ChannelInfo> channels)
        {
            if (pickerOpen) return;
            if (channels.Count == 0)
            {
                MessageBox.Show("Can't load channels: " + (snap.Status ?? "no channels found"), "TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            pickerOpen = true;
            try
            {
                using (var dlg = new ChannelPicker(channels, cfg.Watch))
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    cfg.Watch = dlg.Chosen;
                    cfg.Save();
                    client.SetWatch(cfg.Watch);
                    if (settingsForm != null && !settingsForm.IsDisposed) settingsForm.RefreshWatch();
                }
            }
            finally { pickerOpen = false; }
        }

        static bool OnScreen(int x, int y)
        {
            foreach (var sc in Screen.AllScreens)
                if (sc.WorkingArea.Contains(x + 20, y + 20)) return true;
            return false;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                if (!moveMode) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            hotkeyOk = RegisterHotKey(Handle, HOTKEY_ID, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (int)Keys.O);
            miHide.ShortcutKeyDisplayString = hotkeyOk ? "Ctrl+Shift+O" : "";
            Redraw();
            timer.Start();
            client.Start();

            // The setup signals this event to close us before updating or uninstalling.
            var quit = new Thread(() =>
            {
                try
                {
                    using (var ev = new EventWaitHandle(false, EventResetMode.ManualReset, Installer.QuitEvent))
                        ev.WaitOne();
                    Ui(Close);
                }
                catch { }
            });
            quit.IsBackground = true;
            quit.Start();

            watch = new WatchWindow();
            watch.Location = WatchStartLocation();
            watch.Moved += () =>
            {
                cfg.WX = watch.Left;
                cfg.WY = watch.Top;
                cfg.Save();
            };
            watch.Show();

            // First update check shortly after start, then every 6 hours.
            updateTimer = new System.Windows.Forms.Timer { Interval = 20000 };
            updateTimer.Tick += (s, ev) =>
            {
                updateTimer.Interval = 6 * 60 * 60 * 1000;
                if (cfg.CheckUpdates) CheckForUpdate(false);
            };
            updateTimer.Start();
            if (cfg.IsNew)
            {
                cfg.Save();
                tray.ShowBalloonTip(5000, "TS Overlay is running",
                    "Right-click the headset icon for options. Double-click it to move the overlay.", ToolTipIcon.None);
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && moveMode) m.Result = (IntPtr)HTCAPTION;
            if (m.Msg == WM_EXITSIZEMOVE) SavePosition();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID) ToggleHidden();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == ESC_ID && moveMode) SetMoveMode(false);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            client.Stop();
            if (hotkeyOk) UnregisterHotKey(Handle, HOTKEY_ID);
            if (watch != null) watch.Close();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            base.OnFormClosing(e);
        }

        void Ui(Action a)
        {
            if (!IsHandleCreated || IsDisposed) return;
            try { BeginInvoke(a); } catch { }
        }

        void OnSnapshot(Snapshot s)
        {
            snap = s;
            var now = DateTime.Now;
            var alive = new HashSet<int>();
            foreach (var m in s.Everyone())
            {
                alive.Add(m.Clid);
                if (m.Talking) lastTalk[m.Clid] = now;
                if (!levels.ContainsKey(m.Clid)) levels[m.Clid] = 0f;
            }
            foreach (var id in new List<int>(levels.Keys))
                if (!alive.Contains(id)) { levels.Remove(id); lastTalk.Remove(id); }

            string tip = "TS Overlay – " + (s.Status ?? s.Channel);
            tray.Text = tip.Length > 63 ? tip.Substring(0, 60) + "…" : tip;

            if (s.Problem && s.Status != lastProblem)
                tray.ShowBalloonTip(6000, "TS Overlay", s.Status, ToolTipIcon.Warning);
            lastProblem = s.Problem ? s.Status : null;
            Redraw();
        }

        // Moves every talk level towards its target; true while something is still animating.
        bool Animate(float dt)
        {
            bool busy = false;
            var now = DateTime.Now;
            foreach (var m in snap.Everyone())
            {
                DateTime t;
                bool on = m.Talking || (lastTalk.TryGetValue(m.Clid, out t) && (now - t).TotalMilliseconds < HoldMs);
                if (m.Talking) lastTalk[m.Clid] = now;
                float cur;
                levels.TryGetValue(m.Clid, out cur);
                float target = on ? 1f : 0f;
                float next = on ? Math.Min(1f, cur + FadeIn * dt) : Math.Max(0f, cur - FadeOut * dt);
                levels[m.Clid] = next;
                if (next != target || m.Talking || on) busy = true;
            }
            return busy;
        }

        void OnTick(object sender, EventArgs e)
        {
            tick++;
            long ms = clock.ElapsedMilliseconds;
            float dt = Math.Min(0.1f, (ms - lastFrame) / 1000f);
            lastFrame = ms;

            bool redraw = Animate(dt);
            if (notices.Count > 0)
            {
                notices.RemoveAll(n => n.Until <= DateTime.Now);
                redraw = true;
            }
            if (messages.Count > 0)
            {
                messages.RemoveAll(m => m.Until <= DateTime.Now);
                redraw = true;
            }
            if (redraw) Redraw();

            // Some games push themselves above everything; get back on top every 2 s.
            if (tick % 60 == 0)
            {
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                if (watch != null) watch.KeepOnTop();
            }
        }

        void SavePosition()
        {
            cfg.X = Left;
            cfg.Y = Top;
            cfg.Save();
        }

        void SetMoveMode(bool on)
        {
            moveMode = on;
            if (on && hidden) ToggleHidden();
            int ex = GetWindowLong(Handle, GWL_EXSTYLE);
            ex = on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
            SetWindowLong(Handle, GWL_EXSTYLE, ex);
            miMove.Checked = on;
            if (watch != null) watch.SetMoveMode(on);
            // Esc locks the overlay; only claimed while moving so it doesn't steal Esc in games.
            if (on)
            {
                RegisterHotKey(Handle, ESC_ID, MOD_NOREPEAT, (int)Keys.Escape);
                tray.ShowBalloonTip(3000, "TS Overlay", "Drag the overlay where you want it. Press Esc to lock it.", ToolTipIcon.None);
            }
            else
            {
                UnregisterHotKey(Handle, ESC_ID);
                SavePosition();
                if (watch != null)
                {
                    cfg.WX = watch.Left;
                    cfg.WY = watch.Top;
                    cfg.Save();
                }
            }
            Redraw();
        }

        void ToggleHidden()
        {
            hidden = !hidden;
            miHide.Checked = hidden;
            Redraw();
        }

        public void ResetPosition()
        {
            cfg.X = -1;
            cfg.Y = -1;
            cfg.WX = -1;
            cfg.WY = -1;
            Location = StartLocation();
            if (watch != null) watch.Location = WatchStartLocation();
            SavePosition();
            Redraw();
        }

        void Redraw()
        {
            float pulse = (clock.ElapsedMilliseconds % 1100) / 1100f;
            Bitmap bmp = hidden ? null : Renderer.Render(snap, levels, notices.FindAll(n => n.Cid == 0), messages, cfg, moveMode, dpi, pulse);
            if (bmp == null) bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
            using (bmp) SetBitmap(bmp);

            if (watch != null)
            {
                var wb = RenderWatched(pulse) ?? new Bitmap(1, 1, PixelFormat.Format32bppArgb);
                using (wb) watch.SetBitmap(wb);
            }
        }

        // The followed channels, one card per channel, stacked in the second block.
        Bitmap RenderWatched(float pulse)
        {
            if (hidden || cfg.Watch.Count == 0) return null;
            var noNotes = new List<NoticeItem>();
            var noMessages = new List<MessageItem>();
            var parts = new List<Bitmap>();
            if (snap.Status == null)
            {
                foreach (var g in snap.Watched)
                {
                    var ws = new Snapshot { Channel = g.Name, Members = g.Members };
                    int cid = g.Cid;
                    var b = Renderer.Render(ws, levels, notices.FindAll(n => n.Cid == cid), noMessages, cfg, false, dpi, pulse);
                    if (b != null) parts.Add(b);
                }
            }
            if (moveMode)
                parts.Add(Renderer.Render(new Snapshot { Channel = "Watched channels" }, levels, noNotes, noMessages, cfg, true, dpi, pulse));
            if (parts.Count == 0) return null;

            int gap = (int)(6 * cfg.Scale * dpi), w = 0, h = 0;
            foreach (var p in parts) { w = Math.Max(w, p.Width); h += p.Height; }
            h += gap * (parts.Count - 1);
            var all = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(all))
            {
                g.Clear(Color.Transparent);
                int y = 0;
                foreach (var p in parts)
                {
                    g.DrawImage(p, 0, y, p.Width, p.Height);
                    y += p.Height + gap;
                    p.Dispose();
                }
            }
            return all;
        }

        void SetBitmap(Bitmap bmp)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(memDc, hBmp);
                var size = new SIZE { cx = bmp.Width, cy = bmp.Height };
                var src = new POINT();
                var dst = new POINT { x = Left, y = Top };
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { SelectObject(memDc, old); DeleteObject(hBmp); }
                DeleteDC(memDc);
            }
        }

        void BuildTray()
        {
            var menu = new ContextMenuStrip();
            miMove = new ToolStripMenuItem("Move overlay", null, (s, e) => SetMoveMode(!moveMode));
            miHide = new ToolStripMenuItem("Hide overlay", null, (s, e) => ToggleHidden());
            var miSettings = new ToolStripMenuItem("Settings…", null, (s, e) => ShowSettings());
            miSettings.Font = new Font(miSettings.Font, FontStyle.Bold);

            var title = new ToolStripMenuItem("TS Overlay by thomas673") { Enabled = false };

            menu.Items.Add(title);
            miUpdate = new ToolStripMenuItem("Update", null, (s, e) => InstallUpdate()) { Visible = false };
            miUpdate.Font = new Font(miUpdate.Font, FontStyle.Bold);
            updateSep = new ToolStripSeparator { Visible = false };
            menu.Items.Add(updateSep);
            menu.Items.Add(miUpdate);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miSettings);
            menu.Items.Add(miMove);
            menu.Items.Add(miHide);
            menu.Items.Add(new ToolStripMenuItem("Watch channels…", null, (s, e) => PickWatchChannels()));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, (s, e) => Close()));

            tray = new NotifyIcon
            {
                Icon = Art.MakeIcon(SystemInformation.SmallIconSize.Width),
                Text = "TS Overlay",
                Visible = true,
                ContextMenuStrip = menu,
            };
            tray.DoubleClick += (s, e) => SetMoveMode(!moveMode);
            tray.BalloonTipClicked += (s, e) => { if (balloonIsUpdate) InstallUpdate(); };
            tray.BalloonTipClosed += (s, e) => balloonIsUpdate = false;
        }

        public void ShowSettings()
        {
            if (settingsForm != null && !settingsForm.IsDisposed)
            {
                settingsForm.Activate();
                return;
            }
            settingsForm = new SettingsForm(this, cfg);
            settingsForm.FormClosed += (s, e) => settingsForm = null;
            settingsForm.Show();
        }

        // Called by the settings window after every change.
        public void ApplySettings()
        {
            if (!cfg.PokeAlerts) messages.RemoveAll(m => m.Kind == MessageItem.Poke);
            if (!cfg.ChatAlerts) messages.RemoveAll(m => m.Kind != MessageItem.Poke);
            cfg.Save();
            Redraw();
        }

        public int WatchCount { get { return cfg.Watch.Count; } }

        public void PickWatchChannels()
        {
            if (snap.Status != null)
                MessageBox.Show("Can't load channels: " + snap.Status, "TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
                client.RequestChannels();
        }

        public void ToggleMove() { SetMoveMode(!moveMode); }

        // Runs the GitHub check on a background thread; manual checks also report "up to date" and errors.
        public void CheckForUpdate(bool manual)
        {
            var t = new Thread(() =>
            {
                ReleaseInfo r = null;
                Exception err = null;
                try { r = Updater.Latest(); }
                catch (Exception ex) { err = ex; }
                Ui(() => OnUpdateChecked(r, err, manual));
            });
            t.IsBackground = true;
            t.Start();
        }

        void OnUpdateChecked(ReleaseInfo r, Exception err, bool manual)
        {
            if (r != null && r.Version > Updater.Mine)
            {
                available = r;
                miUpdate.Text = "Update to v" + r.Version + "…";
                miUpdate.Visible = updateSep.Visible = true;
                if (manual || notifiedTag != r.Tag)
                {
                    notifiedTag = r.Tag;
                    balloonIsUpdate = true;
                    tray.ShowBalloonTip(8000, "TS Overlay update available",
                        "Version " + r.Version + " is out. Click here to install it.", ToolTipIcon.Info);
                }
                return;
            }
            if (!manual) return;
            if (err != null)
                MessageBox.Show("Couldn't check for updates:\n" + err.Message, "TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else
                MessageBox.Show("You're up to date (v" + Updater.Mine + ").", "TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // Downloads the setup of the new version, checks it and opens it; the user then clicks Update.
        void InstallUpdate()
        {
            if (available == null || updating) return;
            updating = true;
            var r = available;
            tray.ShowBalloonTip(3000, "TS Overlay", "Downloading version " + r.Version + "…", ToolTipIcon.None);
            var t = new Thread(() =>
            {
                string path = null;
                Exception err = null;
                try { path = Updater.Download(r); }
                catch (Exception ex) { err = ex; }
                Ui(() =>
                {
                    updating = false;
                    if (err != null)
                    {
                        if (MessageBox.Show("The update couldn't be downloaded:\n" + err.Message + "\n\nOpen the download page instead?",
                                "TS Overlay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                            OpenUrl(r.PageUrl);
                        return;
                    }
                    try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                    catch (Exception ex)
                    {
                        MessageBox.Show("The update couldn't be started:\n" + ex.Message, "TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        public static void ShowAbout()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            MessageBox.Show(
                "TS Overlay " + v.Major + "." + v.Minor + "." + v.Build + "\n\n" +
                "Shows who is in your TeamSpeak 3 channel and who is talking.\n" +
                "Works with the ClientQuery plugin that comes with TeamSpeak 3.\n\n" +
                "Hide or show the overlay: Ctrl+Shift+O\n\n" +
                "Made by thomas673\n© 2026 · Open source (GPL-3.0)\n" + Updater.RepoUrl,
                "About TS Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static bool IsStartup()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(RunName) != null;
        }

        public static void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (!on) k.DeleteValue(RunName, false);
                else k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
            }
        }
    }

    // ---------------------------------------------------------------- watched channels block

    // Second click-through overlay window that shows the followed channels.
    class WatchWindow : Form
    {
        const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
                  WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8, GWL_EXSTYLE = -20,
                  WM_NCHITTEST = 0x84, WM_EXITSIZEMOVE = 0x232, HTCAPTION = 2;

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        bool moveMode;
        public event Action Moved;

        public WatchWindow()
        {
            Text = "TS Overlay – watched channels";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(1, 1);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                if (!moveMode) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && moveMode) m.Result = (IntPtr)HTCAPTION;
            if (m.Msg == WM_EXITSIZEMOVE && Moved != null) Moved();
        }

        public void SetMoveMode(bool on)
        {
            moveMode = on;
            if (!IsHandleCreated) return;
            int ex = GetWindowLong(Handle, GWL_EXSTYLE);
            ex = on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
            SetWindowLong(Handle, GWL_EXSTYLE, ex);
        }

        public void KeepOnTop()
        {
            if (IsHandleCreated) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        public void SetBitmap(Bitmap bmp)
        {
            if (!IsHandleCreated) return;
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(memDc, hBmp);
                var size = new SIZE { cx = bmp.Width, cy = bmp.Height };
                var src = new POINT();
                var dst = new POINT { x = Left, y = Top };
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { SelectObject(memDc, old); DeleteObject(hBmp); }
                DeleteDC(memDc);
            }
        }
    }

    // Channel list with checkboxes, in the same tree order as TeamSpeak.
    class ChannelPicker : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        const int EM_SETCUEBANNER = 0x1501;

        readonly List<ChannelInfo> all;
        readonly HashSet<string> chosen;
        readonly List<string> initial;
        readonly TextBox search;
        readonly ListBox list;
        readonly Label countLabel;
        readonly float scale;
        bool searching;

        public ChannelPicker(List<ChannelInfo> channels, List<string> current)
        {
            all = channels;
            initial = new List<string>(current);
            chosen = new HashSet<string>(current);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Watch channels";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ClientSize = new Size(420, 540);
            Font = new Font("Segoe UI", 9.75f);
            BackColor = Color.White;
            Icon = Art.MakeIcon(32);
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            var info = new Label
            {
                Text = "Tick the channels you want to see in the second overlay block.",
                Location = new Point(16, 14), Size = new Size(388, 22), ForeColor = Color.FromArgb(70, 75, 85),
            };
            search = new TextBox { Location = new Point(16, 42), Width = 388 };
            list = new ListBox
            {
                Location = new Point(16, 74), Size = new Size(388, 400),
                DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle,
                ItemHeight = (int)(26 * scale),
            };
            countLabel = new Label { Location = new Point(16, 494), AutoSize = true, ForeColor = Color.FromArgb(110, 115, 125) };
            var btnClear = new LinkLabel { Text = "Clear all", Location = new Point(110, 494), AutoSize = true };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(214, 490), Size = new Size(90, 32), DialogResult = DialogResult.Cancel };
            var btnSave = new Button
            {
                Text = "Save", Location = new Point(314, 490), Size = new Size(90, 32),
                BackColor = Color.FromArgb(46, 120, 230), ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.75f), DialogResult = DialogResult.OK,
            };
            btnSave.FlatAppearance.BorderSize = 0;

            list.DrawItem += DrawItem;
            list.MouseDown += (s, e) =>
            {
                int i = list.IndexFromPoint(e.Location);
                if (i >= 0) Toggle(i);
            };
            list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Space && list.SelectedIndex >= 0) { Toggle(list.SelectedIndex); e.Handled = true; }
            };
            search.TextChanged += (s, e) => Fill();
            search.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Down && list.Items.Count > 0) { list.Focus(); list.SelectedIndex = 0; e.Handled = true; }
            };
            btnClear.LinkClicked += (s, e) => { chosen.Clear(); list.Invalidate(); UpdateCount(); };

            AcceptButton = btnSave;
            CancelButton = btnCancel;
            Controls.AddRange(new Control[] { info, search, list, countLabel, btnClear, btnCancel, btnSave });
            Fill();
            UpdateCount();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SendMessage(search.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search channels…");
            Activate();
            search.Focus();
        }

        // Ticked channels in TeamSpeak order; ones from another server are kept too.
        public List<string> Chosen
        {
            get
            {
                var result = new List<string>();
                foreach (var c in all)
                    if (!c.Spacer && chosen.Contains(c.Name) && !result.Contains(c.Name)) result.Add(c.Name);
                foreach (var n in initial)
                    if (chosen.Contains(n) && !result.Contains(n)) result.Add(n);
                return result;
            }
        }

        void Fill()
        {
            string q = search.Text.Trim();
            searching = q.Length > 0;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var c in all)
            {
                if (!searching) list.Items.Add(c);
                else if (!c.Spacer && c.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) list.Items.Add(c);
            }
            list.EndUpdate();
        }

        void Toggle(int index)
        {
            var c = (ChannelInfo)list.Items[index];
            if (c.Spacer) return;
            if (!chosen.Remove(c.Name)) chosen.Add(c.Name);
            list.Invalidate(list.GetItemRectangle(index));
            UpdateCount();
        }

        void UpdateCount()
        {
            int n = Chosen.Count;
            countLabel.Text = n == 0 ? "None selected" : n == 1 ? "1 selected" : n + " selected";
        }

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var c = (ChannelInfo)list.Items[e.Index];
            var g = e.Graphics;
            var r = e.Bounds;
            bool sel = (e.State & DrawItemState.Selected) != 0 && !c.Spacer;
            using (var b = new SolidBrush(sel ? Color.FromArgb(232, 240, 253) : Color.White)) g.FillRectangle(b, r);

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (c.Spacer)
            {
                using (var f = new Font(list.Font, FontStyle.Bold))
                    TextRenderer.DrawText(g, c.Label, f, new Rectangle(r.X + (int)(8 * scale), r.Y, r.Width - (int)(16 * scale), r.Height),
                        Color.FromArgb(120, 125, 135), flags);
                return;
            }

            int x = r.X + (int)((8 + (searching ? 0 : c.Depth * 16)) * scale);
            var box = CheckBoxRenderer.GetGlyphSize(g, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
            CheckBoxRenderer.DrawCheckBox(g, new Point(x, r.Y + (r.Height - box.Height) / 2),
                chosen.Contains(c.Name) ? System.Windows.Forms.VisualStyles.CheckBoxState.CheckedNormal
                                        : System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
            x += box.Width + (int)(8 * scale);

            int countW = c.Clients > 0 ? (int)(36 * scale) : 0;
            TextRenderer.DrawText(g, c.Label, list.Font, new Rectangle(x, r.Y, r.Right - x - countW - (int)(6 * scale), r.Height),
                Color.FromArgb(30, 34, 42), flags);
            if (c.Clients > 0)
                TextRenderer.DrawText(g, c.Clients.ToString(), list.Font,
                    new Rectangle(r.Right - countW - (int)(8 * scale), r.Y, countW, r.Height),
                    Color.FromArgb(120, 125, 135), flags | TextFormatFlags.Right);
        }
    }

    // ---------------------------------------------------------------- settings window

    // All options in one place, so the tray menu only has the things you use while gaming.
    // Every change applies right away; there is no Save button.
    class SettingsForm : Form
    {
        static readonly float[] Sizes = { 0.85f, 1f, 1.12f, 1.25f, 1.5f };
        static readonly string[] SizeNames = { "Small", "Normal", "Medium", "Large", "Extra large" };
        static readonly int[] Backgrounds = { 0, 120, 195, 240 };
        static readonly string[] BackgroundNames = { "Transparent", "Light", "Normal", "Dark" };

        readonly OverlayForm owner;
        readonly Settings cfg;
        readonly Label watchLabel;
        bool loading = true;
        int y = 8;

        public SettingsForm(OverlayForm owner, Settings cfg)
        {
            this.owner = owner;
            this.cfg = cfg;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "TS Overlay settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.75f);
            BackColor = Color.White;
            Icon = Art.MakeIcon(32);

            Section("Overlay");
            Choice("Size", SizeNames, Nearest(Sizes, cfg.Scale), i => cfg.Scale = Sizes[i]);
            Choice("Background", BackgroundNames, Nearest(Backgrounds, cfg.Opacity), i => cfg.Opacity = Backgrounds[i]);
            Check("Only show who's talking", cfg.OnlyTalking, v => cfg.OnlyTalking = v);
            Check("Show myself", cfg.ShowSelf, v => cfg.ShowSelf = v);
            Check("Hide when TeamSpeak isn't connected", cfg.HideOffline, v => cfg.HideOffline = v);

            Section("Notifications");
            Check("Poke notifications", cfg.PokeAlerts, v => cfg.PokeAlerts = v);
            Check("Chat notifications", cfg.ChatAlerts, v => cfg.ChatAlerts = v);
            Check("Show when someone joins or leaves", cfg.Notices, v => cfg.Notices = v);

            Section("Watch channels");
            watchLabel = new Label { Location = new Point(20, y + 6), AutoSize = true, ForeColor = Color.FromArgb(70, 75, 85) };
            var btnWatch = Btn("Choose channels…", new Point(244, y), 156);
            btnWatch.Click += (s, e) => { if (owner != null) owner.PickWatchChannels(); };
            Controls.Add(watchLabel);
            y += 38;

            Section("General");
            Check("Start with Windows", OverlayForm.IsStartup(), v => OverlayForm.SetStartup(v));
            var auto = Check("Check for updates automatically", cfg.CheckUpdates, v => cfg.CheckUpdates = v);
            var checkNow = new LinkLabel { Text = "Check now", AutoSize = true, Location = new Point(300, auto.Top + 4) };
            checkNow.LinkClicked += (s, e) => { if (owner != null) owner.CheckForUpdate(true); };
            Controls.Add(checkNow);

            // Bottom bar.
            y += 10;
            var line = new Label { Location = new Point(0, y), Size = new Size(420, 1), BackColor = Color.FromArgb(228, 230, 235) };
            Controls.Add(line);
            y += 14;
            var btnMove = Btn("Move overlay", new Point(20, y), 118);
            btnMove.Click += (s, e) => { if (owner != null) owner.ToggleMove(); Close(); };
            var btnReset = Btn("Reset position", new Point(146, y), 118);
            btnReset.Click += (s, e) => { if (owner != null) owner.ResetPosition(); };
            var btnClose = new Button
            {
                Text = "Close", Location = new Point(310, y), Size = new Size(90, 32),
                BackColor = Color.FromArgb(46, 120, 230), ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.75f), DialogResult = DialogResult.Cancel,
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);
            CancelButton = btnClose;
            y += 44;

            var about = new LinkLabel { Text = "About TS Overlay", AutoSize = true, Location = new Point(20, y) };
            about.LinkClicked += (s, e) => OverlayForm.ShowAbout();
            var credit = new Label
            {
                Text = "by thomas673", AutoSize = false, TextAlign = ContentAlignment.TopRight,
                Location = new Point(250, y), Size = new Size(150, 20), ForeColor = Color.FromArgb(140, 145, 155),
            };
            Controls.Add(about);
            Controls.Add(credit);
            y += 30;

            ClientSize = new Size(420, y);
            RefreshWatch();
            loading = false;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }

        public void RefreshWatch()
        {
            int n = owner != null ? owner.WatchCount : cfg.Watch.Count;
            watchLabel.Text = n == 0 ? "No channels followed" : n == 1 ? "Following 1 channel" : "Following " + n + " channels";
        }

        void Changed()
        {
            if (loading) return;
            if (owner != null) owner.ApplySettings();
            else cfg.Save();
        }

        void Section(string title)
        {
            if (y > 8) y += 8;
            Controls.Add(new Label
            {
                Text = title, Location = new Point(16, y), AutoSize = true,
                Font = new Font("Segoe UI Semibold", 10.5f), ForeColor = Color.FromArgb(30, 34, 42),
            });
            y += 30;
        }

        CheckBox Check(string label, bool value, Action<bool> apply)
        {
            var cb = new CheckBox { Text = label, Checked = value, Location = new Point(22, y), AutoSize = true };
            cb.CheckedChanged += (s, e) => { apply(cb.Checked); Changed(); };
            Controls.Add(cb);
            y += 28;
            return cb;
        }

        void Choice(string label, string[] options, int selected, Action<int> apply)
        {
            Controls.Add(new Label { Text = label, Location = new Point(20, y + 4), AutoSize = true });
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(244, y), Width = 156 };
            combo.Items.AddRange(options);
            combo.SelectedIndex = selected;
            combo.SelectedIndexChanged += (s, e) => { apply(combo.SelectedIndex); Changed(); };
            Controls.Add(combo);
            y += 34;
        }

        Button Btn(string text, Point at, int width)
        {
            var b = new Button { Text = text, Location = at, Size = new Size(width, 32), UseVisualStyleBackColor = true };
            Controls.Add(b);
            return b;
        }

        static int Nearest(float[] values, float v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
                if (Math.Abs(values[i] - v) < Math.Abs(values[best] - v)) best = i;
            return best;
        }

        static int Nearest(int[] values, int v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
                if (Math.Abs(values[i] - v) < Math.Abs(values[best] - v)) best = i;
            return best;
        }
    }

    // ---------------------------------------------------------------- update check

    class ReleaseInfo
    {
        public Version Version;
        public string Tag = "", PageUrl = "", AssetUrl = "";
        public long Size;
    }

    // Looks for a newer release on GitHub. Nothing is installed silently: the user clicks
    // "Update", the setup is downloaded and verified, and the normal setup window opens.
    static class Updater
    {
        public const string Repo = "thomasvdnieuwendijk/ts-overlay";
        public const string RepoUrl = "https://github.com/" + Repo;

        static string UserAgent { get { return "TS-Overlay/" + Installer.Short(Installer.MyVersion); } }

        public static Version Mine
        {
            get { var v = Installer.MyVersion; return new Version(v.Major, v.Minor, v.Build); }
        }

        public static ReleaseInfo Latest()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest");
            req.UserAgent = UserAgent;
            req.Accept = "application/vnd.github+json";
            req.Timeout = 15000;
            using (var resp = req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream()))
            {
                var json = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                string tag = json["tag_name"] as string ?? "";
                Version v;
                if (!Version.TryParse(tag.TrimStart('v', 'V'), out v)) return null;
                var r = new ReleaseInfo { Version = new Version(v.Major, v.Minor, Math.Max(0, v.Build)), Tag = tag, PageUrl = json["html_url"] as string ?? RepoUrl };
                var assets = json["assets"] as System.Collections.ArrayList;
                if (assets != null)
                    foreach (Dictionary<string, object> a in assets)
                    {
                        // GitHub turns spaces in file names into dots ("TS.Overlay.Setup.1.6.0.exe").
                        string n = (a["name"] as string ?? "").Replace('.', ' ');
                        if (n.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) < 0 || !n.EndsWith(" exe", StringComparison.OrdinalIgnoreCase)) continue;
                        r.AssetUrl = a["browser_download_url"] as string;
                        r.Size = Convert.ToInt64(a["size"]);
                    }
                return string.IsNullOrEmpty(r.AssetUrl) ? null : r;
            }
        }

        public static string Download(ReleaseInfo r)
        {
            string path = Path.Combine(Path.GetTempPath(), "TS Overlay Setup " + r.Version + ".exe");
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = UserAgent;
                wc.DownloadFile(r.AssetUrl, path);
            }
            if (new FileInfo(path).Length != r.Size) throw new Exception("The download is incomplete.");

            // Once our own exe is signed, an update must be signed by the same publisher.
            string mySigner = Signature.Signer(Application.ExecutablePath);
            if (mySigner != null && (!Signature.IsTrusted(path) || Signature.Signer(path) != mySigner))
            {
                try { File.Delete(path); } catch { }
                throw new Exception("The downloaded update isn't signed by thomas673, so it was not opened.");
            }
            return path;
        }
    }

    static class Signature
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WINTRUST_FILE_INFO { public uint cbStruct; public string pcwszFilePath; public IntPtr hFile; public IntPtr pgKnownSubject; }

        [StructLayout(LayoutKind.Sequential)]
        struct WINTRUST_DATA
        {
            public uint cbStruct; public IntPtr pPolicyCallbackData, pSIPClientData; public uint dwUIChoice, fdwRevocationChecks, dwUnionChoice;
            public IntPtr pFile; public uint dwStateAction; public IntPtr hWVTStateData, pwszURLReference; public uint dwProvFlags, dwUIContext; public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid action, ref WINTRUST_DATA data);

        static readonly Guid VerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        // True when the file has a valid Authenticode signature that Windows trusts.
        public static bool IsTrusted(string path)
        {
            var fi = new WINTRUST_FILE_INFO { cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)), pcwszFilePath = path };
            IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf(fi));
            try
            {
                Marshal.StructureToPtr(fi, pFile, false);
                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                    dwUIChoice = 2,        // no UI
                    dwUnionChoice = 1,     // file
                    pFile = pFile,
                };
                return WinVerifyTrust(IntPtr.Zero, VerifyV2, ref data) == 0;
            }
            finally
            {
                Marshal.DestroyStructure(pFile, typeof(WINTRUST_FILE_INFO));
                Marshal.FreeHGlobal(pFile);
            }
        }

        // Subject of the signing certificate, or null when the file isn't signed.
        public static string Signer(string path)
        {
            try { return X509Certificate.CreateFromSignedFile(path).Subject; }
            catch { return null; }
        }
    }

    // ---------------------------------------------------------------- install / update / uninstall

    static class Installer
    {
        public const string QuitEvent = "Local\\TsOverlay_Quit";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "TS Overlay";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TSOverlay";

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "TS Overlay"); }
        }

        public static string Exe { get { return Path.Combine(Dir, "TS Overlay.exe"); } }

        static string Shortcut
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "TS Overlay.lnk"); }
        }

        public static Version MyVersion { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        public static string Short(Version v) { return v.Major + "." + v.Minor + "." + v.Build; }

        public static bool IsInstalledCopy()
        {
            try { return string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public static Version InstalledVersion()
        {
            if (!File.Exists(Exe)) return null;
            try
            {
                var v = FileVersionInfo.GetVersionInfo(Exe);
                return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart);
            }
            catch { return null; }
        }

        public static bool StartupEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(RunName) != null;
        }

        // Asks running overlays to close (new versions listen for the quit event);
        // older versions that don't listen are closed after a few seconds.
        public static void StopRunning()
        {
            EventWaitHandle ev = null;
            try
            {
                ev = EventWaitHandle.OpenExisting(QuitEvent);
                ev.Set();
            }
            catch { }

            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName("TS Overlay"))
            {
                if (p.Id == me) continue;
                try
                {
                    if (!p.WaitForExit(3000))
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                }
                catch { }
            }

            if (ev != null)
            {
                try { ev.Reset(); } catch { }
                ev.Dispose();
            }
        }

        public static void Install(bool startup, bool shortcut)
        {
            StopRunning();
            Directory.CreateDirectory(Dir);
            for (int i = 0; ; i++)
            {
                try { File.Copy(Application.ExecutablePath, Exe, true); break; }
                catch (IOException) { if (i >= 10) throw; Thread.Sleep(300); }
            }
            SetStartup(startup);
            if (shortcut) CreateShortcut(); else TryDelete(Shortcut);
            RegisterUninstall();
        }

        public static void Launch()
        {
            Process.Start(new ProcessStartInfo(Exe) { WorkingDirectory = Dir, UseShellExecute = true });
        }

        static void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (on) k.SetValue(RunName, "\"" + Exe + "\"");
                else k.DeleteValue(RunName, false);
            }
        }

        static void CreateShortcut()
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
                var lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { Exe });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Dir });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "TS Overlay by thomas673" });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { Exe + ",0" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.ReleaseComObject(lnk);
            }
            finally { Marshal.ReleaseComObject(shell); }
        }

        // Shows up under Settings → Apps, with a working Uninstall button.
        static void RegisterUninstall()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "TS Overlay");
                k.SetValue("DisplayVersion", Short(MyVersion));
                k.SetValue("Publisher", "thomas673");
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        public static void Uninstall()
        {
            StopRunning();
            SetStartup(false);
            TryDelete(Shortcut);
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            for (int i = 0; i < 10 && Directory.Exists(Dir); i++)
            {
                try { Directory.Delete(Dir, true); }
                catch { Thread.Sleep(300); }
            }
            try { if (Directory.Exists(Settings.Dir)) Directory.Delete(Settings.Dir, true); } catch { }
        }

        // Started from Settings → Apps: the installed exe can't delete itself,
        // so it hands over to a temporary copy that does the work.
        public static void StartUninstall()
        {
            if (MessageBox.Show("Remove TS Overlay from this PC?", "TS Overlay",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string tmp = Path.Combine(Path.GetTempPath(), "TS Overlay Uninstall.exe");
            File.Copy(Application.ExecutablePath, tmp, true);
            Process.Start(new ProcessStartInfo(tmp, "--uninstall-now") { UseShellExecute = true });
        }

        public static void UninstallNow()
        {
            Thread.Sleep(500);
            Uninstall();
            MessageBox.Show("TS Overlay has been removed.\n\nThanks for using it!\n– thomas673", "TS Overlay",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    class SetupForm : Form
    {
        readonly Version mine = Installer.MyVersion;
        readonly Version installed = Installer.InstalledVersion();
        readonly Label status, thanks;
        readonly CheckBox cbStartup, cbShortcut, cbLaunch;
        readonly Button btnInstall, btnUninstall, btnClose;

        public SetupForm()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "TS Overlay Setup";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 330);
            Font = new Font("Segoe UI", 9.75f);
            BackColor = Color.White;
            Icon = Art.MakeIcon(32);

            var header = new Panel { Location = new Point(0, 0), Size = new Size(460, 84), BackColor = Color.FromArgb(22, 25, 32) };
            var logo = new PictureBox { Location = new Point(22, 16), Size = new Size(52, 52), SizeMode = PictureBoxSizeMode.Zoom, Image = Art.Draw(128), BackColor = Color.Transparent };
            var title = new Label { Text = "TS Overlay", Location = new Point(88, 16), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 16f) };
            var sub = new Label { Text = "Version " + Installer.Short(mine) + "  ·  by thomas673", Location = new Point(90, 50), AutoSize = true, ForeColor = Color.FromArgb(160, 168, 185) };
            header.Controls.Add(logo);
            header.Controls.Add(title);
            header.Controls.Add(sub);

            status = new Label { Location = new Point(22, 100), Size = new Size(416, 54), ForeColor = Color.FromArgb(40, 44, 52) };

            cbStartup = new CheckBox { Text = "Start with Windows", Location = new Point(24, 160), AutoSize = true, Checked = installed == null || Installer.StartupEnabled() };
            cbShortcut = new CheckBox { Text = "Add to Start menu", Location = new Point(24, 186), AutoSize = true, Checked = true };
            cbLaunch = new CheckBox { Text = "Start TS Overlay when done", Location = new Point(24, 212), AutoSize = true, Checked = true };

            thanks = new Label
            {
                Location = new Point(22, 132), Size = new Size(416, 128), Visible = false,
                ForeColor = Color.FromArgb(40, 44, 52),
            };

            var line = new Panel { Location = new Point(0, 268), Size = new Size(460, 1), BackColor = Color.FromArgb(230, 232, 236) };

            btnUninstall = new Button { Text = "Uninstall", Location = new Point(22, 284), Size = new Size(96, 32), Visible = installed != null };
            btnClose = new Button { Text = "Cancel", Location = new Point(244, 284), Size = new Size(92, 32) };
            btnInstall = new Button
            {
                Location = new Point(346, 284), Size = new Size(92, 32),
                BackColor = Color.FromArgb(46, 120, 230), ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.75f),
            };
            btnInstall.FlatAppearance.BorderSize = 0;

            btnInstall.Click += (s, e) => DoInstall();
            btnUninstall.Click += (s, e) => DoUninstall();
            btnClose.Click += (s, e) => Close();
            AcceptButton = btnInstall;
            CancelButton = btnClose;

            Controls.AddRange(new Control[] { header, status, cbStartup, cbShortcut, cbLaunch, thanks, line, btnUninstall, btnClose, btnInstall });
            ShowState();
        }

        void ShowState()
        {
            string v = Installer.Short(mine);
            if (installed == null)
            {
                btnInstall.Text = "Install";
                status.Text = "TS Overlay shows who is in your TeamSpeak 3 channel and who is talking.\n" +
                              "It installs for your Windows account only. No admin rights needed.";
            }
            else
            {
                string iv = Installer.Short(installed);
                int cmp = mine.CompareTo(installed);
                if (cmp > 0)
                {
                    btnInstall.Text = "Update";
                    status.Text = "Version " + iv + " is installed and will be updated to " + v + ".\n" +
                                  "If TS Overlay is running, it is closed and started again for you.";
                }
                else if (cmp == 0)
                {
                    btnInstall.Text = "Reinstall";
                    status.Text = "Version " + v + " is already installed.\nYou can reinstall it if something is wrong.";
                }
                else
                {
                    btnInstall.Text = "Install";
                    status.Text = "A newer version (" + iv + ") is already installed.\n" +
                                  "Installing this one replaces it with the older version " + v + ".";
                }
            }
        }

        void Busy(string text)
        {
            status.Text = text;
            foreach (Control c in new Control[] { btnInstall, btnUninstall, btnClose, cbStartup, cbShortcut, cbLaunch }) c.Enabled = false;
            Cursor = Cursors.WaitCursor;
            Refresh();
        }

        void Finished()
        {
            Cursor = Cursors.Default;
            status.Height = 26;
            cbStartup.Visible = cbShortcut.Visible = cbLaunch.Visible = false;
            btnInstall.Visible = btnUninstall.Visible = false;
            btnClose.Text = "Close";
            btnClose.Enabled = true;
            btnClose.Location = btnInstall.Location;
            AcceptButton = btnClose;
            btnClose.Focus();
        }

        void DoInstall()
        {
            bool update = installed != null;
            Busy(update ? "Updating…" : "Installing…");
            try
            {
                Installer.Install(cbStartup.Checked, cbShortcut.Checked);
                if (cbLaunch.Checked) Installer.Launch();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                // 4551: blocked by an app control policy (Smart App Control / WDAC),
                // 1260: blocked by group policy (AppLocker / software restriction).
                if (ex.NativeErrorCode != 4551 && ex.NativeErrorCode != 1260) { Failed(ex); return; }
                Cursor = Cursors.Default;
                Installer.Uninstall();
                MessageBox.Show(
                    "Windows blocked TS Overlay from starting on this PC.\n\n" +
                    "This happens when Smart App Control (Windows 11) or a work/school policy only allows apps " +
                    "from known, digitally signed publishers. TS Overlay isn't signed yet, so Windows won't run it here.\n\n" +
                    "Nothing was left behind: the install has been undone.\n\n" +
                    "You can check this under Windows Security → App & browser control → Smart App Control.",
                    "TS Overlay Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
                return;
            }
            catch (Exception ex)
            {
                Failed(ex);
                return;
            }

            string done = !update ? "Installed version " : mine.CompareTo(installed) > 0 ? "Updated to version " : "Reinstalled version ";
            status.Text = done + Installer.Short(mine) + ". ✔";
            thanks.Text = "Thanks for using TS Overlay!\n\n" +
                          (cbLaunch.Checked ? "It's running now: look for the headset icon in your system tray. " : "") +
                          "Right-click that icon for all options.\n\n– thomas673";
            thanks.Visible = true;
            Finished();
        }

        void Failed(Exception ex)
        {
            Cursor = Cursors.Default;
            MessageBox.Show("Something went wrong:\n" + ex.Message, "TS Overlay Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close();
        }

        void DoUninstall()
        {
            if (MessageBox.Show("Remove TS Overlay from this PC?", "TS Overlay Setup",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Busy("Removing…");
            Installer.Uninstall();
            status.Text = "TS Overlay has been removed.";
            thanks.Text = "Thanks for trying TS Overlay!\n\n– thomas673";
            thanks.Visible = true;
            Finished();
        }
    }
}
