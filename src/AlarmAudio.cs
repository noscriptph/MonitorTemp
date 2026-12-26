using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace MonitorTemp
{
    // Alarma sonora en los parlantes del propio PC, a un volumen elegido, dejando el audio como estaba.
    //
    //  1) Core Audio (IMMDeviceEnumerator) lista las salidas de audio activas. Un parlante interno se reconoce porque
    //     su ContainerId es el del propio PC ({00000000-0000-0000-FFFF-FFFFFFFFFFFF}) y su bus no es Bluetooth
    //     (EnumeratorName distinto de BTHENUM/BTHHFENUM/BTHLE). Se prefiere forma "parlantes" (FormFactor 1).
    //  2) IAudioEndpointVolume: se guarda el volumen y el silencio de esa salida, se quita el silencio, se pone el
    //     volumen de la alarma y, al terminar, se restaura exactamente lo que había.
    //  3) waveOut: se busca el dispositivo waveOut que corresponde a esa salida (DRV_QUERYFUNCTIONINSTANCEID) y se
    //     reproduce ahí, aunque la salida predeterminada de Windows sea un parlante o audífono Bluetooth.
    public static class AlarmAudio
    {
        const string InternalContainer = "{00000000-0000-0000-ffff-ffffffffffff}";

        public class Endpoint { public string Id, Name, Enumerator, Container; public uint FormFactor; public bool IsBluetooth => Enumerator.StartsWith("BTH", StringComparison.OrdinalIgnoreCase); public bool IsInternal => string.Equals(Container, InternalContainer, StringComparison.OrdinalIgnoreCase) && !IsBluetooth; }

        // Reproduce PCM 16 bits mono. volumePct 1–100. internalOnly: usar parlantes del PC (si no hay, la salida predeterminada).
        public static string Play(short[] pcm, int rate, int volumePct, bool internalOnly)
        {
            string used = "predeterminada";
            IAudioEndpointVolume vol = null;
            float oldLevel = -1; bool oldMute = false;
            var ctx = Guid.Empty;
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev = null; Endpoint target = null;
                if (internalOnly)
                {
                    var list = List(en);
                    target = list.Find(e => e.IsInternal && e.FormFactor == 1) ?? list.Find(e => e.IsInternal) ?? list.Find(e => !e.IsBluetooth);
                    if (target != null) en.GetDevice(target.Id, out dev);
                }
                if (dev == null) en.GetDefaultAudioEndpoint(0, 1, out dev);   // eRender, eMultimedia
                if (target == null && dev != null) { dev.GetId(out string id); target = new Endpoint { Id = id, Name = "predeterminada", Enumerator = "", Container = "" }; }
                used = target?.Name ?? used;

                // volumen: guardar, quitar silencio, fijar el de la alarma
                var iid = typeof(IAudioEndpointVolume).GUID;
                dev.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out object o);
                vol = (IAudioEndpointVolume)o;
                vol.GetMasterVolumeLevelScalar(out oldLevel);
                vol.GetMute(out oldMute);
                vol.SetMute(false, ref ctx);
                vol.SetMasterVolumeLevelScalar(Math.Max(0.01f, Math.Min(1f, volumePct / 100f)), ref ctx);

                PlayWaveOut(pcm, rate, WaveOutIndexFor(target?.Id));
            }
            finally
            {
                try { if (vol != null && oldLevel >= 0) { vol.SetMasterVolumeLevelScalar(oldLevel, ref ctx); vol.SetMute(oldMute, ref ctx); } } catch { }
            }
            return used;
        }

        public static List<Endpoint> List(IMMDeviceEnumerator en = null)
        {
            var r = new List<Endpoint>();
            en = en ?? (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            en.EnumAudioEndpoints(0 /*eRender*/, 1 /*ACTIVE*/, out IMMDeviceCollection col);
            col.GetCount(out uint n);
            for (uint i = 0; i < n; i++)
            {
                col.Item(i, out IMMDevice d);
                d.GetId(out string id);
                d.OpenPropertyStore(0, out IPropertyStore ps);
                r.Add(new Endpoint
                {
                    Id = id,
                    Name = PropStr(ps, KeyFriendly) ?? id,
                    Enumerator = PropStr(ps, KeyEnumerator) ?? "",
                    Container = PropGuid(ps, KeyContainer) ?? "",
                    FormFactor = PropUInt(ps, KeyFormFactor)
                });
            }
            return r;
        }

        // ---------------- waveOut ----------------
        [StructLayout(LayoutKind.Sequential)] struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }
        [StructLayout(LayoutKind.Sequential)] struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }
        [DllImport("winmm.dll")] static extern int waveOutGetNumDevs();
        [DllImport("winmm.dll")] static extern int waveOutMessage(IntPtr hwo, uint msg, IntPtr dw1, IntPtr dw2);
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, IntPtr dev, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutSetVolume(IntPtr h, uint vol);
        const uint DRV_QUERYFUNCTIONINSTANCEID = 0x0811, DRV_QUERYFUNCTIONINSTANCEIDSIZE = 0x0812;

        static int WaveOutIndexFor(string endpointId)
        {
            if (string.IsNullOrEmpty(endpointId)) return -1;
            int n = waveOutGetNumDevs();
            for (int i = 0; i < n; i++)
            {
                IntPtr pSize = Marshal.AllocHGlobal(4);
                try
                {
                    Marshal.WriteInt32(pSize, 0);
                    if (waveOutMessage((IntPtr)i, DRV_QUERYFUNCTIONINSTANCEIDSIZE, pSize, IntPtr.Zero) != 0) continue;
                    int size = Marshal.ReadInt32(pSize);
                    if (size <= 0 || size > 4096) continue;
                    IntPtr buf = Marshal.AllocHGlobal(size);
                    try
                    {
                        if (waveOutMessage((IntPtr)i, DRV_QUERYFUNCTIONINSTANCEID, buf, (IntPtr)size) != 0) continue;
                        if (string.Equals(Marshal.PtrToStringUni(buf), endpointId, StringComparison.OrdinalIgnoreCase)) return i;
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
                finally { Marshal.FreeHGlobal(pSize); }
            }
            return -1;   // WAVE_MAPPER
        }

        static void PlayWaveOut(short[] pcm, int rate, int devIndex)
        {
            var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = rate, nAvgBytesPerSec = rate * 2, nBlockAlign = 2, wBitsPerSample = 16 };
            if (waveOutOpen(out IntPtr h, (IntPtr)devIndex, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                throw new Exception("No se pudo abrir la salida de audio.");
            int bytes = pcm.Length * 2;
            IntPtr data = Marshal.AllocHGlobal(bytes);
            int hsz = Marshal.SizeOf(typeof(WAVEHDR));
            IntPtr hdr = Marshal.AllocHGlobal(hsz);
            try
            {
                waveOutSetVolume(h, 0xFFFFFFFF);    // volumen propio de la reproducción al máximo (el general lo fija Core Audio)
                Marshal.Copy(pcm, 0, data, pcm.Length);
                Marshal.StructureToPtr(new WAVEHDR { lpData = data, dwBufferLength = (uint)bytes }, hdr, false);
                waveOutPrepareHeader(h, hdr, hsz);
                waveOutWrite(h, hdr, hsz);
                int flagsOff = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");
                var until = DateTime.Now.AddMilliseconds(pcm.Length * 1000.0 / rate + 3000);
                while ((Marshal.ReadInt32(hdr, flagsOff) & 1 /*WHDR_DONE*/) == 0 && DateTime.Now < until) Thread.Sleep(20);
                waveOutReset(h);
                waveOutUnprepareHeader(h, hdr, hsz);
            }
            finally { waveOutClose(h); Marshal.FreeHGlobal(hdr); Marshal.FreeHGlobal(data); }
        }

        // ---------------- Core Audio COM ----------------
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDeviceCollection { int GetCount(out uint n); int Item(uint i, out IMMDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDevice
        {
            int Activate(ref Guid iid, int clsCtx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            int OpenPropertyStore(int access, out IPropertyStore ps);
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            int GetState(out int st);
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPropertyStore
        {
            int GetCount(out uint n);
            int GetAt(uint i, out PROPERTYKEY k);
            int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr n);
            int UnregisterControlChangeNotify(IntPtr n);
            int GetChannelCount(out uint n);
            int SetMasterVolumeLevel(float db, ref Guid ctx);
            int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
            int GetMasterVolumeLevel(out float db);
            int GetMasterVolumeLevelScalar(out float level);
            int SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
            int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
            int GetChannelVolumeLevel(uint ch, out float db);
            int GetChannelVolumeLevelScalar(uint ch, out float level);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }
        [StructLayout(LayoutKind.Sequential)] public struct PROPERTYKEY { public Guid fmtid; public uint pid; public PROPERTYKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }
        [StructLayout(LayoutKind.Explicit, Size = 24)] public struct PROPVARIANT { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p; [FieldOffset(8)] public uint ui4; }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);

        static PROPERTYKEY KeyFriendly = new PROPERTYKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        static PROPERTYKEY KeyEnumerator = new PROPERTYKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);
        static PROPERTYKEY KeyContainer = new PROPERTYKEY("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2);
        static PROPERTYKEY KeyFormFactor = new PROPERTYKEY("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 0);

        static string PropStr(IPropertyStore ps, PROPERTYKEY k)
        {
            try { if (ps.GetValue(ref k, out var v) != 0) return null; try { return v.vt == 31 ? Marshal.PtrToStringUni(v.p) : null; } finally { PropVariantClear(ref v); } }
            catch { return null; }
        }
        static uint PropUInt(IPropertyStore ps, PROPERTYKEY k)
        {
            try { if (ps.GetValue(ref k, out var v) != 0) return 0; try { return v.vt == 19 ? v.ui4 : 0; } finally { PropVariantClear(ref v); } }
            catch { return 0; }
        }
        static string PropGuid(IPropertyStore ps, PROPERTYKEY k)
        {
            try
            {
                if (ps.GetValue(ref k, out var v) != 0) return null;
                try { return v.vt == 72 && v.p != IntPtr.Zero ? ((Guid)Marshal.PtrToStructure(v.p, typeof(Guid))).ToString("B") : null; }
                finally { PropVariantClear(ref v); }
            }
            catch { return null; }
        }
    }
}
