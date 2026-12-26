using System;
using System.Threading;
using Windows.Media.Transcoding;
using Windows.Media.MediaProperties;
using Windows.Storage;
using Windows.Foundation;

internal static class Export {
    static void Wait(IAsyncInfo op) {
        while (op.Status == AsyncStatus.Started) Thread.Sleep(45);
        if (op.Status==AsyncStatus.Error) throw op.ErrorCode;
        if (op.Status==AsyncStatus.Canceled) throw new OperationCanceledException();
    }
    static StorageFile Open(string path) {
        var op=StorageFile.GetFileFromPathAsync(path);
        Wait(op);
        return op.GetResults();
    }
    internal static void Mp3(string input, string output) {
        var profile = MediaEncodingProfile.CreateMp3(AudioEncodingQuality.Medium);
        profile.Audio.ChannelCount = 1;
        profile.Audio.SampleRate = 44100;
        profile.Audio.Bitrate = 64000;
        var prep = new MediaTranscoder().PrepareFileTranscodeAsync(Open(input),Open(output),profile);
        Wait(prep);
        var job = prep.GetResults();
        if (!job.CanTranscode) throw new InvalidOperationException(job.FailureReason.ToString());
        var encode = job.TranscodeAsync();
        Wait(encode);
        encode.GetResults();
    }
}
