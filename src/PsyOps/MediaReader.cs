using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace PsyOps
{
    /// <summary>
    /// Reads audio with Windows' own decoder (Media Foundation): web radio, mp3, aac, m4a, flac, wma, from the disk or the web, without end and
    /// with little memory. A thread decodes into a ring, the game's audio thread takes from it. Interfaces are called through their tables:
    /// the game's runtime has no COM.
    /// </summary>
    internal sealed class MediaReader : IDisposable
    {
        public int Channels, Rate;
        public volatile bool Ready, Failed, Ended;
        public volatile string Error;

        readonly string _url; readonly Thread _t; volatile bool _stop;
        float[] _ring; long _w, _r; readonly object _lock = new object();

        public MediaReader(string url)
        {
            _url = url; _t = new Thread(Work) { IsBackground = true, Name = "PsyOps audio" }; _t.Start();
        }

        public int Buffered { get { lock (_lock) return (int)(_w - _r); } }

        /// <summary>Called by the audio thread: silence when the net is late.</summary>
        public void Read(float[] data)
        {
            int n = 0;
            lock (_lock)
                if (_ring != null) for (; n < data.Length && _r < _w; n++) data[n] = _ring[_r++ % _ring.Length];
            for (; n < data.Length; n++) data[n] = 0f;
        }

        public void Dispose() { _stop = true; }

        // ------------------------------------------------------------------ Media Foundation

        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr r, uint f);
        [DllImport("mfplat.dll")] static extern int MFStartup(uint v, uint f);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr t);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr attributes, out IntPtr reader);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DRelease(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSelect(IntPtr p, uint stream, int on);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGetType(IntPtr p, uint stream, out IntPtr type);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSetType(IntPtr p, uint stream, IntPtr reserved, IntPtr type);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSeek(IntPtr p, ref Guid format, IntPtr variant);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DRead(IntPtr p, uint stream, uint control, out uint actual, out uint flags, out long time, out IntPtr sample);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGetU32(IntPtr p, ref Guid key, out uint v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSetGuid(IntPtr p, ref Guid key, ref Guid v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DBuffer(IntPtr p, out IntPtr buffer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DLock(IntPtr p, out IntPtr data, out int max, out int len);

        static T F<T>(IntPtr o, int slot) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size));
        static void Free(ref IntPtr o) { if (o != IntPtr.Zero) F<DRelease>(o, 2)(o); o = IntPtr.Zero; }
        static void Must(int hr, string what) { if (hr < 0) throw new Exception(what + " 0x" + hr.ToString("X8")); }

        const uint First = 0xFFFFFFFD, All = 0xFFFFFFFE;
        static Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            Audio = new Guid("73647561-0000-0010-8000-00aa00389b71"), Float = new Guid("00000003-0000-0010-8000-00aa00389b71"),
            NCh = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), NRate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), Null = Guid.Empty;

        void Work()
        {
            IntPtr reader = IntPtr.Zero;
            try
            {
                CoInitializeEx(IntPtr.Zero, 0);
                Must(MFStartup(0x00020070, 1), "MFStartup");
                Must(MFCreateSourceReaderFromURL(_url, IntPtr.Zero, out reader), "open");
                F<DSelect>(reader, 4)(reader, All, 0);
                Must(F<DSelect>(reader, 4)(reader, First, 1), "no audio");
                Must(MFCreateMediaType(out IntPtr want), "type");
                try
                {
                    var set = F<DSetGuid>(want, 24); set(want, ref Major, ref Audio); set(want, ref Sub, ref Float);
                    Must(F<DSetType>(reader, 7)(reader, First, IntPtr.Zero, want), "decoder");
                }
                finally { Free(ref want); }
                Format(reader);
                int empty = 0;
                while (!_stop)
                {
                    if (Buffered > Rate * Channels * 6) { Thread.Sleep(40); continue; }
                    Must(F<DRead>(reader, 9)(reader, First, 0, out _, out uint flags, out _, out IntPtr sample), "read");
                    if (sample != IntPtr.Zero) { empty = 0; try { Push(sample); } finally { Free(ref sample); } }
                    if ((flags & 1) != 0) throw new Exception("stream error");
                    if ((flags & 0x20) != 0) { int c = Channels, r = Rate; Format(reader); if (c != Channels || r != Rate) throw new Exception("format changed"); }
                    if ((flags & 2) != 0)
                    {
                        // from the top again: a file goes on without end
                        if (++empty > 2 || !Rewind(reader)) { Ended = true; break; }
                    }
                }
            }
            catch (Exception e) { Error = e.Message; Failed = true; Plugin.Log("Media: " + e.Message + " (" + _url + ")"); }
            finally { try { Free(ref reader); } catch { } }
        }

        void Format(IntPtr reader)
        {
            Must(F<DGetType>(reader, 6)(reader, First, out IntPtr now), "format");
            try
            {
                var get = F<DGetU32>(now, 7); Must(get(now, ref NCh, out uint c), "channels"); Must(get(now, ref NRate, out uint r), "rate");
                if (c < 1 || c > 8 || r < 8000 || r > 192000) throw new Exception("format " + c + "x" + r);
                Channels = (int)c; Rate = (int)r;
            }
            finally { Free(ref now); }
            lock (_lock) if (_ring == null) _ring = new float[Rate * Channels * 12];
        }

        float[] _tmp = new float[0];

        void Push(IntPtr sample)
        {
            Must(F<DBuffer>(sample, 41)(sample, out IntPtr b), "buffer");
            try
            {
                Must(F<DLock>(b, 3)(b, out IntPtr data, out _, out int len), "lock");
                try
                {
                    int n = len / 4; if (_tmp.Length < n) _tmp = new float[n];
                    Marshal.Copy(data, _tmp, 0, n);
                    for (int i = 0; i < n && !_stop;)
                    {
                        lock (_lock) for (; i < n && _w - _r < _ring.Length; i++) _ring[_w++ % _ring.Length] = _tmp[i];
                        if (i < n) Thread.Sleep(20);
                    }
                    if (Buffered > Rate * Channels) Ready = true;
                }
                finally { F<DRelease>(b, 4)(b); }
            }
            finally { Free(ref b); }
        }

        bool Rewind(IntPtr reader)
        {
            // PROPVARIANT, VT_I8 = 0
            IntPtr v = Marshal.AllocHGlobal(24);
            try
            {
                for (int i = 0; i < 24; i += 4) Marshal.WriteInt32(v, i, 0);
                Marshal.WriteInt16(v, 0, 20);
                if (Buffered > 0) Ready = true;
                return F<DSeek>(reader, 8)(reader, ref Null, v) >= 0;
            }
            finally { Marshal.FreeHGlobal(v); }
        }
    }
}
