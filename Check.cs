using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
class Check {
    static void Assert(bool ok,string info){if(!ok)throw new Exception(info);Console.WriteLine("PASS "+info);}
    static void Tone(Recorder r,int ms,bool signal) {
        for(int i=0;i<ms*16;i++)r.Push((short)(signal?8000*Math.Sin(i*Math.PI/18):0));
    }
    [MTAThread] static void Main(){
        var path=Path.Combine(Environment.CurrentDirectory,"tests-"+Guid.NewGuid().ToString("N").Substring(0,6));Directory.CreateDirectory(path);
        string b=Path.Combine(path,"Test");
        Recorder r=new Recorder();r.Stop=false;r.Compact=false;
        r.Run(b,delegate{
            Tone(r,1500,false);Assert(r.Waiting&&r.Samples==0,"skip initial silence");
            Tone(r,1000,true);Assert(!r.Waiting,"resume on audio");
            Tone(r,5000,false);Assert(r.Waiting,"pause after two seconds");
            int s=r.Samples;Tone(r,5000,false);Assert(r.Samples==s,"ignore long pauses");
            Tone(r,1000,true);Assert(!r.Waiting&&r.Samples==s+21120,"pre-roll and resume");
            r.Manual=true;s=r.Samples;Tone(r,1200,true);Assert(r.Samples==s,"manual pause");
            r.Manual=false;r.ResetGate();Tone(r,200,true);
        });
        if(r.Error!=null)throw r.Error;
        byte[] data=File.ReadAllBytes(r.Saved);
        Assert(data.Length==44+r.Samples*2&&BitConverter.ToInt32(data,40)==r.Samples*2&&BitConverter.ToInt32(data,24)==16000,"WAV duration and header");
        r=new Recorder();r.Run(b,delegate{Tone(r,1500,false);});
        Assert(r.Saved==""&&!File.Exists(b+" (2).wav")&&File.Exists(b+".wav"),"no blank audio and no overwrite");
        r=new Recorder();r.Auto=false;
        r.Run(b,delegate{
            using(var dev=new Speaker()){
                dev.Hz=48000;dev.channels=2;dev.kind=3;dev.step=4;dev.stride=8;
                float[] stereo=new float[96000];for(int i=0;i<48000;i++)stereo[2*i]=stereo[2*i+1]=(float)(.22*Math.Sin(i*Math.PI/52));
                GCHandle pin=GCHandle.Alloc(stereo,GCHandleType.Pinned);
                try{for(int j=0;j<4;j++)dev.Mix(pin.AddrOfPinnedObject(),48000,false,r);}finally{pin.Free();}
            }
        });
        Console.WriteLine(r.Error+" "+r.Warning+" "+r.Saved);
        Assert(r.Samples==64000 && r.Peak>5000,"48 kHz float stereo downmix");
        Assert(r.Saved.EndsWith(" (2).mp3")&&new FileInfo(r.Saved).Length>26000,"Windows MP3 encoder");
        r=new Recorder();r.Compact=false;
        r.Run(b,delegate{Tone(r,1000,true);throw new IOException("Simulated lost device");});
        Assert(r.Error!=null && new FileInfo(r.Saved).Length==32044,"partial WAV after interrupted device");
        r=new Recorder();r.Compact=false;r.Auto=false;
        r.Run(b,delegate{Tone(r,3200,false);Tone(r,2000,true);});
        Assert(r.Samples==83200,"optional silence retention");
        using(var device=new Speaker()){device.Connect();Console.WriteLine("Output format "+device.Hz+" Hz "+device.channels+" channels");device.Start();Thread.Sleep(60);}
        Console.WriteLine("PASS WASAPI loopback initialization, no packets read");
    }
}
