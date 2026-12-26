using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

class Ripple {
    Window window;
    TextBlock state, clock, file;
    Button record, pause, stop, path, format;
    CheckBox auto;
    DispatcherTimer tick;
    Recorder rec;
    Thread worker;
    string stem, last="",baseName="";
    bool mp3=true, mini, quitting, compactOnStart;
    readonly string pref=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RippleRecorder","settings.txt");
    readonly Border[] bars=new Border[25];
    static readonly Brush mint=ColorOf("#57E3C5"), amber=ColorOf("#FFCB71"), red=ColorOf("#FF8178"), muted=ColorOf("#34465D");
    static Brush ColorOf(string color){var b=(Brush)new BrushConverter().ConvertFromString(color);b.Freeze();return b;}
    T UI<T>(string id) where T:class {return window.FindName(id) as T;}
    Button Btn(string id){return UI<Button>(id);}
    static string DefaultName(){return "Lesson "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");}
    string Extension{get{return mp3?".mp3":".wav";}}
    static string NewName(string name){
        string root=name;int i=1;
        while(File.Exists(name+".wav") || File.Exists(name+".mp3"))name=root+" ("+(++i)+")";
        return name;
    }
    internal Ripple(){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ripple.xaml"))
            window=(Window)XamlReader.Load(s);
        var area=SystemParameters.WorkArea;
        window.Left=Math.Max(area.Left,area.Right-window.Width-22);window.Top=area.Top+32;
        clock=UI<TextBlock>("Time");state=UI<TextBlock>("State");file=UI<TextBlock>("FileName");
        auto=UI<CheckBox>("Auto");record=Btn("Record");pause=Btn("Pause");stop=Btn("StopBtn");
        path=Btn("PathBtn");format=Btn("Format");
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"Ripple");
        try{
            if(File.Exists(pref)){
                var settings=File.ReadAllLines(pref);
                if(settings.Length==3 && Directory.Exists(settings[0])){
                    folder=settings[0];mp3=settings[1]!="wav";auto.IsChecked=settings[2]!="off";
                }
            }
        }catch{}
        stem=baseName=Path.Combine(folder,DefaultName());
        SetPath();
        for(int i=0;i<bars.Length;i++){
            var b=new Border{Height=5,Width=4,Margin=new Thickness(1,0,1,0),CornerRadius=new CornerRadius(1),Background=muted};
            UI<StackPanel>("Level").Children.Add(b);bars[i]=b;
        }
        UI<Grid>("Bar").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)window.DragMove();};
        Btn("Quit").Click+=(s,e)=>window.Close();
        Btn("Mini").Click+=(s,e)=>Toggle();
        Btn("MinBtn").Click+=(s,e)=>window.WindowState=WindowState.Minimized;
        Btn("Folder").Click+=(s,e)=>{
            try{
                string dir=Path.GetDirectoryName(stem);Directory.CreateDirectory(dir);
                if(File.Exists(last)) Process.Start("explorer.exe","/select,\""+last+"\"");
                else Process.Start("explorer.exe","\""+dir+"\"");
            }catch(Exception err){Alert(err.Message);}
        };
        format.Click+=(s,e)=>{mp3=!mp3;SetPath();};
        path.Click+=(s,e)=>ChooseFile();
        record.Click+=(s,e)=>Start();
        pause.Click+=(s,e)=>{if(rec!=null && !rec.Stop){rec.Manual=!rec.Manual;Refresh();}};
        stop.Click+=(s,e)=>Finish();
        window.Closing+=(s,e)=>{
            if(worker!=null){
                e.Cancel=true;
                if(!rec.Stop && MessageBox.Show(window,"Stop and save before closing?","Ripple",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes){
                    if(worker!=null){quitting=true;Finish();}else{e.Cancel=false;}
                }else if(rec!=null && rec.Stop)quitting=true;
            }
        };
        tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        tick.Tick+=(s,e)=>Refresh();
    }
    void Toggle(){
        mini=!mini;
        UI<Grid>("Controls").Visibility=UI<Grid>("Files").Visibility=mini?Visibility.Collapsed:Visibility.Visible;
        window.Height=mini?132:208;
        Btn("Mini").Content=mini?"\uE740":"\uE73F";
        Btn("Mini").ToolTip=mini?"Show file and pause settings":"Compact view";
        window.Top=Math.Max(SystemParameters.WorkArea.Top,Math.Min(window.Top,SystemParameters.WorkArea.Bottom-window.Height));
    }
    void SetPath(){
        format.Content=mp3?"MP3":"WAV";
        file.Text=Path.GetFileName(stem)+Extension;
        path.ToolTip="Choose folder and name\n"+stem+Extension;
    }
    void Alert(string msg){MessageBox.Show(window,msg,"Ripple",MessageBoxButton.OK,MessageBoxImage.Information);}
    void ChooseFile(){
        try{
            var folder=Path.GetDirectoryName(stem);
            if(!Directory.Exists(folder))folder=Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            var dialog=new SaveFileDialog{Title="Choose recording name and folder",InitialDirectory=folder,
                FileName=Path.GetFileName(stem),Filter="MP3 audio (*.mp3)|*.mp3|WAV audio (*.wav)|*.wav",
                FilterIndex=mp3?1:2,OverwritePrompt=false,AddExtension=true,CheckPathExists=true,ValidateNames=true};
            if(dialog.ShowDialog(window)!=true)return;
            string p=dialog.FileName;
            mp3=dialog.FilterIndex==1;
            if(p.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".mp3",StringComparison.OrdinalIgnoreCase))p=p.Substring(0,p.Length-4);
            if(String.IsNullOrWhiteSpace(Path.GetFileName(p)))throw new IOException("Enter a file name.");
            baseName=p;stem=NewName(baseName);last="";SetPath();Status("Ready",mint);
        }catch(Exception e){Alert(e.Message);}
    }
    void Start(){
        if(worker!=null)return;
        try{
            stem=NewName(baseName);
            string folder=Path.GetDirectoryName(stem);Directory.CreateDirectory(folder);
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(pref));
                File.WriteAllLines(pref,new[]{folder,mp3?"mp3":"wav",auto.IsChecked==true?"on":"off"});
            }catch{}
            SetPath();last="";
            rec=new Recorder{Auto=auto.IsChecked==true,Compact=mp3};
            var local=rec;string name=stem;
            worker=new Thread(new ThreadStart(delegate{local.Run(name,local.Capture);}));
            worker.SetApartmentState(ApartmentState.MTA);worker.IsBackground=false;
            worker.Start();
            compactOnStart=!mini;if(compactOnStart)Toggle();
            path.IsEnabled=format.IsEnabled=record.IsEnabled=auto.IsEnabled=false;
            pause.IsEnabled=stop.IsEnabled=true;tick.Start();Refresh();
        }catch(Exception e){worker=null;Alert(e.Message);}
    }
    void Finish(){
        if(worker==null)return;rec.Stop=true;pause.IsEnabled=stop.IsEnabled=false;Status("Saving…",amber);
    }
    void Status(string text,Brush color){state.Text=text;state.Foreground=color;}
    void PauseMode(bool on){
        if(UI<TextBlock>("PauseText").Text==(on?"Resume":"Pause"))return;
        UI<TextBlock>("PauseText").Text=on?"Resume":"Pause";
        UI<System.Windows.Shapes.Path>("PauseIcon").Data=Geometry.Parse(on?"M0,0 L10,6 L0,12 Z":"M0,0 H4 V12 H0 Z M7,0 H11 V12 H7 Z");
    }
    void Refresh(){
        if(worker==null)return;
        bool done=!worker.IsAlive;
        if(done)worker.Join();
        clock.Text=TimeSpan.FromSeconds(rec.Samples/16000).ToString(@"hh\:mm\:ss");
        int level=rec.Manual||rec.Stop||done||rec.Peak==0?0:Math.Max(0,Math.Min(25,(int)(26+9*Math.Log10(rec.Peak/32768.0))));
        for(int i=0;i<bars.Length;i++)bars[i].Background=i>=level?muted:i<21?mint:amber;
        PauseMode(!done&&rec.Manual);
        if(done){
            tick.Stop();worker=null;
            if(compactOnStart && mini)Toggle();
            path.IsEnabled=record.IsEnabled=auto.IsEnabled=format.IsEnabled=true;
            pause.IsEnabled=stop.IsEnabled=false;
            last=rec.Saved;
            if(last!=""){
                file.Text=Path.GetFileName(last);
                path.ToolTip="Saved to "+last+"\nClick to set the next recording name.";
            }
            if(rec.Error!=null){
                Status("Recording stopped",red);
                Alert((last==""?"Check your default speakers and save folder.":"Partial audio saved to "+last)+"\n\n"+rec.Error.Message);
            }else if(rec.Warning!=""){
                Status(last==""?"No sound":"Saved • "+Path.GetExtension(last).Substring(1).ToUpperInvariant(),amber);
                Alert(rec.Warning+(last==""?"\nCheck playback and the default Windows output.":"\n"+last));
            }else Status("Saved  •  "+(mp3?"MP3":"WAV"),mint);
            if(quitting)window.Close();return;
        }
        if(rec.Stop)Status(rec.Encoding?"Saving MP3…":"Saving…",amber);
        else if(rec.Manual)Status("Paused",amber);
        else if(!rec.Ready)Status("Starting…",mint);
        else if(rec.Waiting)Status(rec.Samples==0?"Waiting for sound":"Auto-paused",amber);
        else Status("Recording",red);
    }
    internal void Show(){new Application().Run(window);}
#if PREVIEW
    internal void Preview(string name,bool small) {
        if(small)Toggle();
        var root=(FrameworkElement)window.Content;
        root.Measure(new Size(window.Width,window.Height));root.Arrange(new Rect(0,0,window.Width,window.Height));root.UpdateLayout();
        var image=new RenderTargetBitmap((int)window.Width,(int)window.Height,96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using(var output=File.Create(name))encoder.Save(output);
    }
#endif
    [STAThread] static void Main(){
        try{
            var app=new Ripple();
#if PREVIEW
            app.Preview("full.png",false);
            app.Status("Recording",red);app.record.IsEnabled=false;app.pause.IsEnabled=app.stop.IsEnabled=true;
            app.clock.Text="00:03:27"; for(int i=0;i<17;i++)app.bars[i].Background=mint;
            app.Preview("mini.png",true);
            app.PauseMode(true); app.Status("Paused",amber);
            app.Preview("paused.png",false);
#else
            app.Show();
#endif
        }catch(Exception ex){
#if PREVIEW
            Console.WriteLine(ex.ToString());Environment.ExitCode=1;
#else
            MessageBox.Show(ex.Message,"Ripple");
#endif
        }
    }
}
