using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Whisper.net;

namespace Dsh;

public sealed class Dictation {
  public static readonly Dictation Shared = new();

  public sealed record ModelChoice(string Id, string File, long Bytes, double WerEn, string Note) {
    public string Url => "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/" + File;
  }

  public static readonly IReadOnlyList<ModelChoice> Models = new[] {
    new ModelChoice("tiny", "ggml-tiny.en.bin", 77_704_715, 16.0,
    "Fastest, 75 MB. Noticeably lossy on names and jargon."),
    new ModelChoice("base", "ggml-base.en.bin", 147_964_211, 11.6,
    "The old default, 141 MB. Struggles with technical terms."),
    new ModelChoice("small", "ggml-small.en.bin", 487_614_201, 8.7,
    "Good balance, 465 MB."),
    new ModelChoice("turbo", "ggml-large-v3-turbo-q8_0.bin", 874_188_075, 6.4,
    "Best accuracy per second, 834 MB. Matches full precision on real " +
    "dictation and is faster than medium. Multilingual."),
  };

  public static ModelChoice DefaultModel => Models.First(m => m.Id == "turbo");

  public static ModelChoice ModelById(string? id) =>
      Models.FirstOrDefault(m => m.Id == id) ?? DefaultModel;

  public static string ModelsDir =>
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
          "Library", "Application Support", "dsh-proper", "models");

  public static ModelChoice ActiveModel => ModelById(Settings.Shared.DictationModel);

  public static string ModelPath => Path.Combine(ModelsDir, ActiveModel.File);

  public bool IsModelReady {
    get {
      string p = ModelPath;
      return File.Exists(p) && new FileInfo(p).Length > ActiveModel.Bytes * 9 / 10;
    }
  }

  private readonly object _gate = new();
  private WhisperFactory? _factory;
  private WhisperProcessor? _processor;
  private Task? _download;

  public enum State { NotDownloaded, Downloading, Ready, Failed }

  public State ModelState { get; private set; } = Dictation.State.NotDownloaded;
  public string? ModelError { get; private set; }
  public int Progress { get; private set; }

  public event Action? ModelChanged;

  public Task EnsureModelAsync() {
    lock (_gate) {
      if (IsModelReady) { ModelState = State.Ready; return Task.CompletedTask; }
      return _download ??= DownloadAsync();
    }
  }

  private async Task DownloadAsync() {
    ModelState = State.Downloading;
    Progress = 0;
    ModelChanged?.Invoke();
    try {
      Directory.CreateDirectory(ModelsDir);
      ModelChoice model = ActiveModel;
      string tmp = ModelPath + ".part";
      using HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
      using HttpResponseMessage resp = await http.GetAsync(model.Url, HttpCompletionOption.ResponseHeadersRead);
      if (!resp.IsSuccessStatusCode)
        throw new InvalidOperationException($"Model download failed: HTTP {(int)resp.StatusCode}");
      long total = resp.Content.Headers.ContentLength ?? model.Bytes;
      await using (Stream src = await resp.Content.ReadAsStreamAsync())
      await using (FileStream dst = File.Create(tmp)) {
        byte[] buf = new byte[1 << 20];
        long done = 0;
        int n;
        while ((n = await src.ReadAsync(buf)) > 0) {
          await dst.WriteAsync(buf.AsMemory(0, n));
          done += n;
          Progress = (int)(done * 100 / Math.Max(1, total));
        }
      }
      if (new FileInfo(tmp).Length < model.Bytes * 9 / 10)
        throw new InvalidOperationException("Model download was truncated.");
      File.Move(tmp, ModelPath, overwrite: true);
      ModelState = State.Ready;
      ModelError = null;
      Progress = 100;
    } catch (Exception ex) {
      ModelState = State.Failed;
      ModelError = ex.Message;
    } finally {
      lock (_gate) _download = null;
      ModelChanged?.Invoke();
    }
  }

  public async Task<string> TranscribeAsync(Stream audio, CancellationToken ct = default) {
    if (!IsModelReady) throw new InvalidOperationException("Dictation model is not downloaded yet.");
    string wav = await NormaliseAsync(audio, ct);
    try {
      if (IsSilent(wav)) return "";
      WhisperProcessor proc = GetProcessor();
      StringBuilder sb = new System.Text.StringBuilder();
      await using FileStream fs = File.OpenRead(wav);
      await foreach (SegmentData seg in proc.ProcessAsync(fs, ct))
        sb.Append(seg.Text);
      return Clean(sb.ToString());
    } finally {
      try { File.Delete(wav); } catch { }
    }
  }

  private static bool IsSilent(string wavPath) {
    using FileStream fs = File.OpenRead(wavPath);
    using BinaryReader reader = new BinaryReader(fs);
    fs.Seek(44, SeekOrigin.Begin);
    long total = 0, loud = 0;
    int peak = 0;
    while (fs.Position + 2 <= fs.Length) {
      short s = reader.ReadInt16();
      int a = Math.Abs((int)s);
      if (a > peak) peak = a;
      if (a > 500) loud++;
      total++;
    }
    if (total == 0) return true;
    return peak < 500 || loud * 1000 / total < 5;
  }

  private static string Clean(string raw) {
    string s = System.Text.RegularExpressions.Regex.Replace(raw, @"\[[^\]]*\]", " ");
    s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ");
    s = s.Trim();
    return s.Any(char.IsLetterOrDigit) ? s : "";
  }

  private WhisperProcessor GetProcessor() {
    lock (_gate) {
      if (_processor != null) return _processor;
      _factory ??= WhisperFactory.FromPath(ModelPath);
      _processor = _factory.CreateBuilder()
          .WithLanguage("en")
          .WithThreads(Math.Max(2, Environment.ProcessorCount / 2))
          .Build();
      return _processor;
    }
  }

  private static async Task<string> NormaliseAsync(Stream audio, CancellationToken ct) {
    string src = Path.Combine(Path.GetTempPath(), $"dsh-dict-{Guid.NewGuid():N}.in");
    string dst = Path.ChangeExtension(src, ".wav");
    try {
      await using (FileStream f = File.Create(src)) await audio.CopyToAsync(f, ct);
      using (FileStream input = File.OpenRead(src))
        ConvertWav(input, File.Create(dst));
      return dst;
    } catch {
      try { File.Delete(dst); } catch { }
      throw;
    } finally {
      try { File.Delete(src); } catch { }
    }
  }

  private static void ConvertWav(Stream input, Stream output) {
    using BinaryReader r = new BinaryReader(input);
    long length = input.Length;
    if (new string(r.ReadChars(4)) != "RIFF") throw new InvalidDataException("not a WAV file");
    r.ReadUInt32();
    if (new string(r.ReadChars(4)) != "WAVE") throw new InvalidDataException("not a WAV file");

    int channels = 0, bits = 0, rate = 0, format = 1;
    while (input.Position + 8 <= length) {
      string id = new string(r.ReadChars(4));
      uint size = r.ReadUInt32();
      if (id == "fmt ") {
        format = r.ReadUInt16();
        channels = r.ReadUInt16();
        rate = (int)r.ReadUInt32();
        r.ReadUInt32();
        r.ReadUInt16();
        bits = r.ReadUInt16();
        if (size > 16) r.ReadBytes((int)size - 16);
        if ((size & 1) == 1) r.ReadByte();
      } else if (id == "data") {
        if (channels <= 0 || rate <= 0 || bits <= 0)
          throw new InvalidDataException("WAV data before fmt chunk");
        int frames = (int)(size / (channels * (bits / 8)));
        float[] mono = new float[frames];
        for (int i = 0; i < frames; i++) {
          float sum = 0;
          for (int c = 0; c < channels; c++)
            sum += format == 3 ? r.ReadSingle() : ReadInt(r, bits);
          mono[i] = sum / channels;
        }
        if (frames == 0) break;
        WriteWav16k(output, mono, rate);
        return;
      } else if (size > length - input.Position) {
        break;
      } else {
        r.ReadBytes((int)size);
        if ((size & 1) == 1) r.ReadByte();
      }
    }
    throw new InvalidDataException("WAV has no data chunk");
  }

  private static float ReadInt(BinaryReader r, int bits) => bits switch {
    8 => (r.ReadByte() - 128) / 128f,
    16 => r.ReadInt16() / 32768f,
    24 => (r.ReadByte() | (r.ReadByte() << 8) | ((sbyte)r.ReadByte() << 16)) / 8388608f,
    32 => r.ReadInt32() / 2147483648f,
    _ => throw new InvalidDataException($"unsupported WAV depth {bits}"),
  };

  private static void WriteWav16k(Stream output, float[] mono, int rate) {
    const int target = 16000;
    int n = rate == target ? mono.Length : (int)((long)mono.Length * target / rate);
    using BinaryWriter w = new BinaryWriter(output);
    w.Write("RIFF"u8);
    w.Write(36 + n * 2);
    w.Write("WAVE"u8);
    w.Write("fmt "u8);
    w.Write(16);
    w.Write((short)1);
    w.Write((short)1);
    w.Write(target);
    w.Write(target * 2);
    w.Write((short)2);
    w.Write((short)16);
    w.Write("data"u8);
    w.Write(n * 2);
    for (int i = 0; i < n; i++) {
      double pos = rate == target ? i : i * (double)rate / target;
      int i0 = Math.Min((int)pos, mono.Length - 1);
      int i1 = Math.Min(i0 + 1, mono.Length - 1);
      float v = mono[i0] + (mono[i1] - mono[i0]) * (float)(pos - i0);
      w.Write((short)Math.Clamp(v * 32767f, -32768f, 32767f));
    }
  }

  public void Select(string id) {
    Settings.Shared.DictationModel = ModelById(id).Id;
    Reset();
    ModelState = IsModelReady ? State.Ready : State.NotDownloaded;
    Progress = 0;
    ModelChanged?.Invoke();
  }

  public void Reset() {
    lock (_gate) {
      _processor?.Dispose();
      _processor = null;
      _factory?.Dispose();
      _factory = null;
    }
  }
}
