using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TinyTaskPro
{
    internal static class StepType
    {
        public const byte Move = 0;
        public const byte Down = 1;
        public const byte Up = 2;
        public const byte Wheel = 3;
        public const byte KeyDown = 4;
        public const byte KeyUp = 5;
    }

    internal sealed class Step
    {
        public int Time;          // ms since recording start
        public byte Type;
        public int X;
        public int Y;
        public int Data;          // button / wheel delta / virtual key
        public int Flags;         // keyboard scan + extended bit
        public int ImgOffX;       // click position relative to captured image
        public int ImgOffY;
        public byte[] Image;      // PNG template (click-image detection)
    }

    internal sealed class Recording
    {
        public long CreatedTicks = DateTime.Now.Ticks;
        public List<Step> Steps = new List<Step>();

        private static readonly byte[] Magic = new byte[] { 0x4D, 0x54, 0x54, 0x52, 0x45, 0x43, 0x31, 0x00 }; // "MTTREC1\0"

        public byte[] Serialize()
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Magic);
                w.Write(1); // version
                w.Write(CreatedTicks);
                w.Write(Steps.Count);
                for (int i = 0; i < Steps.Count; i++)
                {
                    Step s = Steps[i];
                    w.Write(s.Time);
                    w.Write(s.Type);
                    w.Write(s.X);
                    w.Write(s.Y);
                    w.Write(s.Data);
                    w.Write(s.Flags);
                    w.Write(s.ImgOffX);
                    w.Write(s.ImgOffY);
                    int len = s.Image == null ? 0 : s.Image.Length;
                    w.Write(len);
                    if (len > 0) w.Write(s.Image, 0, len);
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        public static Recording Deserialize(byte[] data)
        {
            if (data == null || data.Length < 24) throw new InvalidDataException("Dados vazios.");
            using (MemoryStream ms = new MemoryStream(data))
            using (BinaryReader r = new BinaryReader(ms))
            {
                byte[] m = r.ReadBytes(8);
                for (int i = 0; i < 8; i++) if (m[i] != Magic[i]) throw new InvalidDataException("Assinatura inválida.");
                int version = r.ReadInt32();
                if (version != 1) throw new InvalidDataException("Versão não suportada: " + version);
                Recording rec = new Recording();
                rec.CreatedTicks = r.ReadInt64();
                int count = r.ReadInt32();
                if (count < 0 || count > 2000000) throw new InvalidDataException("Quantidade de eventos inválida.");
                for (int i = 0; i < count; i++)
                {
                    Step s = new Step();
                    s.Time = r.ReadInt32();
                    s.Type = r.ReadByte();
                    s.X = r.ReadInt32();
                    s.Y = r.ReadInt32();
                    s.Data = r.ReadInt32();
                    s.Flags = r.ReadInt32();
                    s.ImgOffX = r.ReadInt32();
                    s.ImgOffY = r.ReadInt32();
                    int len = r.ReadInt32();
                    if (len < 0 || len > 4 * 1024 * 1024) throw new InvalidDataException("Imagem inválida.");
                    if (len > 0) s.Image = r.ReadBytes(len);
                    rec.Steps.Add(s);
                }
                return rec;
            }
        }
    }

    internal sealed class Payload
    {
        public Recording Rec;
        public double Speed = 1.0;
        public int Loops = 1;

        private static readonly byte[] TailMagic = new byte[] { 0x4D, 0x54, 0x50, 0x4B }; // "MTPK"

        public byte[] Serialize()
        {
            byte[] rec = Rec.Serialize();
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(rec.Length);
                w.Write(rec);
                w.Write(Speed);
                w.Write(Loops);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static Payload Parse(byte[] data)
        {
            using (MemoryStream ms = new MemoryStream(data))
            using (BinaryReader r = new BinaryReader(ms))
            {
                int recLen = r.ReadInt32();
                if (recLen <= 0 || recLen > data.Length) throw new InvalidDataException("Payload inválido.");
                byte[] rec = r.ReadBytes(recLen);
                Payload p = new Payload();
                p.Rec = Recording.Deserialize(rec);
                p.Speed = r.ReadDouble();
                p.Loops = r.ReadInt32();
                if (p.Speed < 0.05 || p.Speed > 200) p.Speed = 1.0;
                return p;
            }
        }

        public static void Append(string sourceExe, string targetExe, Payload payload)
        {
            File.Copy(sourceExe, targetExe, true);
            byte[] data = payload.Serialize();
            using (FileStream fs = new FileStream(targetExe, FileMode.Append, FileAccess.Write, FileShare.None))
            {
                fs.Write(data, 0, data.Length);
                fs.Write(BitConverter.GetBytes((long)data.Length), 0, 8);
                fs.Write(TailMagic, 0, 4);
                fs.Flush();
            }
        }

        public static Payload TryReadFile(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] all;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (fs.Length < 16 || fs.Length > 512L * 1024 * 1024) return null;
                all = new byte[fs.Length];
                int off = 0;
                while (off < all.Length)
                {
                    int n = fs.Read(all, off, all.Length - off);
                    if (n <= 0) break;
                    off += n;
                }
            }
            if (all.Length < 16) return null;
            int t = all.Length - 4;
            if (all[t] != TailMagic[0] || all[t + 1] != TailMagic[1] || all[t + 2] != TailMagic[2] || all[t + 3] != TailMagic[3])
                return null;
            long len = BitConverter.ToInt64(all, all.Length - 12);
            if (len <= 0 || len > all.Length - 12) return null;
            int start = (int)(all.Length - 12 - len);
            byte[] payload = new byte[len];
            Buffer.BlockCopy(all, start, payload, 0, (int)len);
            try { return Parse(payload); }
            catch { return null; }
        }
    }

    /// <summary>Small UTF-8 INI store (compatible in spirit with TinyTask's settings file).</summary>
    internal sealed class IniFile
    {
        private readonly string _path;
        private readonly SortedDictionary<string, string> _values =
            new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IniFile(string path)
        {
            _path = path;
            Load();
        }

        public string Path { get { return _path; } }

        private void Load()
        {
            try
            {
                if (!File.Exists(_path)) return;
                string[] lines = File.ReadAllLines(_path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    _values[key] = val;
                }
            }
            catch { /* settings are best-effort */ }
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("; TinyTask Pro - configuracao");
                sb.AppendLine("[TinyTaskPro]");
                foreach (KeyValuePair<string, string> kv in _values)
                {
                    sb.Append(kv.Key);
                    sb.Append('=');
                    sb.AppendLine(kv.Value);
                }
                File.WriteAllText(_path, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public string Get(string key, string def)
        {
            string v;
            if (_values.TryGetValue(key, out v)) return v;
            return def;
        }

        public int GetInt(string key, int def)
        {
            string v = Get(key, null);
            int n;
            if (v != null && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            return def;
        }

        public double GetDouble(string key, double def)
        {
            string v = Get(key, null);
            double n;
            if (v != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return n;
            return def;
        }

        public void Set(string key, string value)
        {
            _values[key] = value;
            Save();
        }

        public void SetInt(string key, int value)
        {
            Set(key, value.ToString(CultureInfo.InvariantCulture));
        }

        public void SetDouble(string key, double value)
        {
            Set(key, value.ToString("0.####", CultureInfo.InvariantCulture));
        }
    }
}
