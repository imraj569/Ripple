using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class AudioDevices {}
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
interface IDevices {
    void Unused();
    void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
}
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("D666063F-1587-4E43-81F1-B948E807363F")]
interface IDevice {
    void Activate(ref Guid iid,int ctx,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
}
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
interface IClient {
    void Initialize(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
    void GetBufferSize(out uint n);
    void GetStreamLatency(out long n);
    void GetCurrentPadding(out uint n);
    void IsFormatSupported(int m,IntPtr fmt,IntPtr near);
    void GetMixFormat(out IntPtr format);
    void GetDevicePeriod(out long d,out long m);
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle(IntPtr h);
    void GetService(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object service);
}
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
interface IPackets {
    void GetBuffer(out IntPtr p,out uint frames,out uint flags,IntPtr pos,IntPtr qpc);
    void ReleaseBuffer(uint frames);
    void GetNextPacketSize(out uint frames);
}

// All COM objects stay on one MTA worker. eRender + LOOPBACK never opens a microphone.
sealed class Speaker : IDisposable {
    IDevices devices; IDevice endpoint; IClient client; IPackets packets;
    bool running;
    internal int Hz, channels, stride, step, kind;
    internal void Connect() {
        devices = (IDevices)new AudioDevices();
        devices.GetDefaultAudioEndpoint(0,1,out endpoint);
        object obj;
        Guid id = typeof(IClient).GUID;
        endpoint.Activate(ref id,23,IntPtr.Zero,out obj); client=(IClient)obj;
        IntPtr fmt; client.GetMixFormat(out fmt);
        try {
            kind=(ushort)Marshal.ReadInt16(fmt);
            channels=Marshal.ReadInt16(fmt,2);
            Hz=Marshal.ReadInt32(fmt,4);
            stride=Marshal.ReadInt16(fmt,12);
            step=Marshal.ReadInt16(fmt,14)/8;
            if(kind==65534) kind=Marshal.ReadInt32(fmt,24);
            if(Hz<8000 || channels<1 || stride < step*channels ||
               !((kind==3 && step==4)||(kind==1 && step>=2 && step<=4)))
                throw new NotSupportedException("Use a standard stereo playback device.");
            client.Initialize(0,0x20000,1000000,0,fmt,IntPtr.Zero);
        } finally {Marshal.FreeCoTaskMem(fmt);}
        id=typeof(IPackets).GUID;
        client.GetService(ref id,out obj); packets=(IPackets)obj;
    }
    internal void Start(){client.Start();running=true;}
    internal bool Read(Recorder rec, bool ignore) {
        uint n; packets.GetNextPacketSize(out n); if(n==0)return false;
        IntPtr p; uint flags;
        packets.GetBuffer(out p,out n,out flags,IntPtr.Zero,IntPtr.Zero);
        if(n==0)return false;
        try {if(!ignore) Mix(p,(int)n,(flags&2)!=0,rec);}
        finally {packets.ReleaseBuffer(n);}
        return true;
    }
    double sum; int phase, count;
    internal void Clear(){sum=phase=count=0;}
    internal unsafe void Mix(IntPtr data,int frames,bool silent,Recorder rec) {
        byte* p=(byte*)data;
        for(int i=0;i<frames;i++,p+=stride) {
            double mono=0;
            if(!silent){
                for(int c=0;c<channels;c++){
                    byte* q=p+c*step;
                    if(kind==3) mono+=*(float*)q;
                    else if(step==2)mono+=(*(short*)q)/32768.0;
                    else if(step==3)mono+=((q[2]<<24)|(q[1]<<16)|(q[0]<<8))/2147483648.0;
                    else mono+=(*(int*)q)/2147483648.0;
                }
                mono/=channels;
            }
            sum+=mono;count++;phase+=16000;
            if(phase>=Hz) {
                double v=sum/count;
                short value=(short)(Math.Max(-1,Math.Min(1,v))*32767);
                do {rec.Push(value);phase-=Hz;} while(phase>=Hz);
                sum=0;count=0;
            }
        }
    }
    public void Dispose() {
        if(running)try{client.Stop();}catch(COMException){}
        foreach(object o in new object[]{packets,client,endpoint,devices})
            if(o!=null)Marshal.ReleaseComObject(o);
    }
}

sealed class Recorder {
    internal volatile bool Stop, Manual, Waiting, Ready, Encoding;
    internal volatile int Peak, Samples;
    internal bool Auto=true, Compact=true;
    internal string Saved="", Warning="";
    internal Exception Error;
    internal int threshold=65; // approximately -54 dB peak
    BinaryWriter writer;
    readonly short[] block=new short[320]; // 20 ms
    readonly short[] lead=new short[16*320];
    int used,quiet,head,buffered,lastHeader;
    bool hasSignal;
    void Header(){
        long old=writer.BaseStream.Position;
        writer.Seek(0,SeekOrigin.Begin);
        writer.Write(0x46464952);writer.Write(36+Samples*2);
        writer.Write(0x45564157);writer.Write(0x20746D66);writer.Write(16);
        writer.Write((short)1);writer.Write((short)1);writer.Write(16000);writer.Write(32000);
        writer.Write((short)2);writer.Write((short)16);
        writer.Write(0x61746164);writer.Write(Samples*2);
        writer.Flush();writer.BaseStream.Position=Math.Max(44,old);lastHeader=Samples;
    }
    void Write(short[] data,int pos,int length){
        if(Samples>1000000000)throw new IOException("WAV duration limit reached.");
        for(int i=0;i<length;i++)writer.Write(data[pos+i]);
        Samples+=length;
        if(Samples-lastHeader>=80000) Header();
    }
    internal void Push(short x) {
        block[used++]=x;
        if(used==block.Length)FlushBlock();
    }
    internal void FlushBlock(){
        int n=used;used=0;if(n==0||Manual)return;
        int peak=0;
        for(int i=0;i<n;i++)peak=Math.Max(peak,Math.Abs((int)block[i]));
        Peak=peak;
        bool voice=peak>=threshold;
        if(voice) hasSignal=true;
        if(!Auto || voice) {
            if(buffered>0) {
                int a=(head-buffered+lead.Length)%lead.Length;
                int len=Math.Min(buffered,lead.Length-a);
                Write(lead,a,len);Write(lead,0,buffered-len);
            }
            quiet=buffered=head=0;
            Waiting=false;Write(block,0,n);return;
        }
        if(!Waiting) {
            Write(block,0,n);quiet+=n;
            if(quiet>=32000)Waiting=true;
        } else {
            for(int i=0;i<n;i++){lead[head]=block[i];head=(head+1)%lead.Length;}
            buffered=Math.Min(lead.Length,buffered+n);
        }
    }
    internal void ResetGate(){
        quiet=used=head=buffered=Peak=0;Waiting=Auto;
    }
    internal void Capture(){
        using(var dev=new Speaker()){
            dev.Connect();dev.Start();Ready=true;
            var clock=Stopwatch.StartNew();
            bool paused=false;
            while(!Stop) {
                bool manual=Manual;
                if(manual!=paused){
                    if(manual){used=0;Peak=0;}else ResetGate();
                    dev.Clear();clock.Restart();paused=manual;
                }
                bool got=false;
                while(!Stop && Manual==paused && dev.Read(this,paused))got=true;
                if(got || paused)clock.Restart();
                else {
                    long ms=clock.ElapsedMilliseconds;
                    if(ms>85)Peak=0;
                    // WASAPI may send no packets at all when playback stops.
                    if(ms>=2000 && Auto && !Waiting){FlushBlock();Waiting=true;quiet=head=buffered=0;dev.Clear();}
                    if(!Auto && ms>=200){for(int j=0;j<3200;j++)Push(0);clock.Restart();}
                }
                Thread.Sleep(8);
            }
        }
    }
    static string Available(string basename) {
        for(int j=1;j<10000;j++){
            string path=basename+(j==1?"":" ("+j+")");
            if(!File.Exists(path+".wav")&&!File.Exists(path+".mp3"))return path;
        }
        throw new IOException("Choose a new recording name.");
    }
    internal void Run(string basename,Action capture) {
        string wav=null;
        bool created=false;
        try {
            string stem=Available(basename);wav=stem+".wav";
            using(writer=new BinaryWriter(new FileStream(wav,FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536))){
                created=true;Header();ResetGate();
                try{capture();}finally{FlushBlock();Header();}
            }
            if(Samples==0 || (!hasSignal && Auto)){
                File.Delete(wav);Warning="No sound detected. No audio saved.";return;
            }
            Saved=wav;
            if(!Compact)return;
            Encoding=true;
            string temp=stem+"."+Guid.NewGuid().ToString("N").Substring(0,8)+".mp3";
            bool ownTemp=false;
            try{
                using(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){ownTemp=true;}
                Export.Mp3(wav,temp);
                if(new FileInfo(temp).Length<160)throw new IOException("MP3 contains no audio.");
                File.Move(temp,stem+".mp3");ownTemp=false;
                Saved=stem+".mp3";File.Delete(wav);
            }catch(Exception ex){
                Warning=Saved==wav?"MP3 unavailable. WAV saved.":"MP3 and WAV both saved.";
                if(ownTemp)try{File.Delete(temp);}catch{}
                Debug.WriteLine(ex);
            }
        }catch(Exception ex){
            Error=ex;
            if(created && Samples>0)Saved=wav;
            else if(created)try{File.Delete(wav);}catch{}
        }finally {Encoding=false;}
    }
}
