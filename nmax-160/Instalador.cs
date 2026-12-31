// Instalador do mod Yamaha NMAX 160 ABS para RIDE 4.
// Compila com o csc do .NET Framework 4 (C# 5): sem $"", sem ?. e sem nameof.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Ride4Nmax
{
    // ------------------------------------------------------------------ pacote

    class Fonte
    {
        public string Pak, Nome;    // em que .pak do jogo esta, e o nome la dentro
        public byte[] Indice, Sha;  // hash que o proprio .pak guarda (conferencia rapida) e o do conteudo
        public int Tam;
    }

    // Pneu do jogo encolhido para o aro 13: a conta e refeita aqui, com os vertices do jogo de quem instala.
    class Pneu
    {
        public int Fonte, Pos, N;
        public double R0, R1, W0, W, Re;

        public void Calcular(byte[] a, byte[] saida, int p)
        {
            for (int i = 0; i < N; i++, p += 12)
            {
                int o = Pos + 12 * i;
                double x = BitConverter.ToSingle(a, o), y = BitConverter.ToSingle(a, o + 4), z = BitConverter.ToSingle(a, o + 8);
                double q = Math.Sqrt(x * x + z * z);
                double k = (17.0 + (q - R0) / (R1 - R0) * (Re - 17.0)) / q;
                Buffer.BlockCopy(new[] { (float)(x * k), (float)(y * W / W0), (float)(z * k) }, 0, saida, p, 12);
            }
        }
    }

    // Como passar o .pak da Zontes de "so Zontes" para "Zontes + NMAX", ou de volta. As listas novas saem das que ja estao nele.
    class Ajuste
    {
        public int Tam, TamNovo, TamListas, TamOps, TamLit;
        public byte[] Indice, ShaNovo, Ops, Lit;
        public int[][] Trechos, Ordem;      // {pos, n} das listas velhas; {0 = do .pak velho ou 1 = das listas novas, pos, n}
    }

    class Pacote
    {
        public string Versao, Nome, Telegram, Arte, Pak, Marca, ChaveSave;
        public List<Fonte> Fontes = new List<Fonte>();
        public List<Pneu> Pneus = new List<Pneu>();
        public HashSet<string> Trocados = new HashSet<string>();   // arquivos do jogo que o mod substitui (listas e textos)
        public int Tam, TamOps;
        public byte[] ShaPak, ShaIndice, Ops;
        public string MarcaZontes;
        public Ajuste Entra, Sai;       // o que muda no .pak da Zontes quando a NMAX entra e quando ela sai
        byte[] b;
        int p;

        public static Pacote Ler()
        {
            var pc = new Pacote();
            pc.b = Recurso("pacote.bin");
            if (Encoding.ASCII.GetString(pc.b, 0, 6) != "R4NMX1") throw new InvalidDataException("pacote");
            pc.p = 6;
            pc.Versao = pc.Texto(); pc.Nome = pc.Texto(); pc.Telegram = pc.Texto(); pc.Arte = pc.Texto();
            pc.Pak = pc.Texto(); pc.Marca = pc.Texto(); pc.ChaveSave = pc.Texto();
            int n = pc.Varint();
            for (int i = 0; i < n; i++)
                pc.Fontes.Add(new Fonte { Pak = pc.Texto(), Nome = pc.Texto(), Indice = pc.Bytes(20), Sha = pc.Bytes(32), Tam = pc.Varint() });
            n = pc.Varint();
            for (int i = 0; i < n; i++) pc.Trocados.Add(pc.Texto());
            n = pc.Varint();
            for (int i = 0; i < n; i++)
                pc.Pneus.Add(new Pneu { Fonte = pc.Varint(), Pos = pc.Varint(), N = pc.Varint(), R0 = pc.Duplo(), R1 = pc.Duplo(), W0 = pc.Duplo(), W = pc.Duplo(), Re = pc.Duplo() });
            pc.Tam = pc.Varint();
            pc.ShaPak = pc.Bytes(32);
            pc.ShaIndice = pc.Bytes(20);
            pc.TamOps = pc.Varint();
            pc.Ops = pc.Bytes(pc.Varint());
            pc.b = Recurso("zontes.bin");
            if (Encoding.ASCII.GetString(pc.b, 0, 6) != "R4NZ01") throw new InvalidDataException("zontes");
            pc.p = 6;
            pc.MarcaZontes = pc.Texto();
            pc.Entra = pc.LerAjuste();
            pc.Sai = pc.LerAjuste();
            pc.b = null;
            return pc;
        }

        static byte[] Recurso(string nome)
        {
            using (var rec = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
            using (var ms = new MemoryStream())
            {
                rec.CopyTo(ms);
                return ms.ToArray();
            }
        }

        Ajuste LerAjuste()
        {
            var a = new Ajuste { Tam = Varint(), Indice = Bytes(20), TamNovo = Varint(), ShaNovo = Bytes(32), Trechos = Grupos(2), TamListas = Varint() };
            a.TamOps = Varint();
            a.Ops = Bytes(Varint());
            a.TamLit = Varint();
            a.Lit = Bytes(Varint());
            a.Ordem = Grupos(3);
            return a;
        }

        int[][] Grupos(int n)
        {
            var r = new int[Varint()][];
            for (int i = 0; i < r.Length; i++)
            {
                r[i] = new int[n];
                for (int k = 0; k < n; k++) r[i][k] = Varint();
            }
            return r;
        }

        int Varint() { return Motor.Varint(b, ref p); }
        double Duplo() { double d = BitConverter.ToDouble(b, p); p += 8; return d; }

        byte[] Bytes(int n)
        {
            var r = new byte[n];
            Buffer.BlockCopy(b, p, r, 0, n);
            p += n;
            return r;
        }

        string Texto()
        {
            int n = Varint();
            string s = Encoding.UTF8.GetString(b, p, n);
            p += n;
            return s;
        }
    }

    // Decodificador LZMA (formato publico do 7-Zip), um bloco por vez.
    static class Lzma
    {
        class Arv { public readonly ushort[] P; public Arv(int bits) { P = Novo(1 << bits); } }
        static ushort[] Novo(int n) { var r = new ushort[n]; for (int i = 0; i < n; i++) r[i] = 1024; return r; }

        class Tamanho
        {
            public ushort[] Escolha = Novo(2);
            public ushort[][] Baixo = new ushort[16][], Medio = new ushort[16][];
            public ushort[] Alto = Novo(256);
            public Tamanho() { for (int i = 0; i < 16; i++) { Baixo[i] = Novo(8); Medio[i] = Novo(8); } }
        }

        class Leitor
        {
            public byte[] D; public int I; public uint Faixa = 0xFFFFFFFF, Cod;
            public void Iniciar() { I++; for (int i = 0; i < 4; i++) Cod = Cod << 8 | D[I++]; }

            public int Bit(ushort[] p, int k)
            {
                uint lim = (Faixa >> 11) * p[k];
                int r;
                if (Cod < lim) { Faixa = lim; p[k] += (ushort)((2048 - p[k]) >> 5); r = 0; }
                else { Faixa -= lim; Cod -= lim; p[k] -= (ushort)(p[k] >> 5); r = 1; }
                if (Faixa < 1u << 24) { Faixa <<= 8; Cod = Cod << 8 | D[I++]; }
                return r;
            }

            public int Diretos(int n)
            {
                uint r = 0;
                while (n-- > 0)
                {
                    Faixa >>= 1;
                    uint t = 0 - ((Cod - Faixa) >> 31);     // 0 se Cod >= Faixa
                    Cod -= Faixa & ~t;
                    if (Faixa < 1u << 24) { Faixa <<= 8; Cod = Cod << 8 | D[I++]; }
                    r = r << 1 | (1 - (t & 1));
                }
                return (int)r;
            }

            public int Arvore(ushort[] p, int n) { int m = 1; for (int i = 0; i < n; i++) m = m << 1 | Bit(p, m); return m - (1 << n); }

            public int Inversa(ushort[] p, int ini, int n)
            {
                int m = 1, s = 0;
                for (int i = 0; i < n; i++) { int b = Bit(p, ini + m); m = m << 1 | b; s |= b << i; }
                return s;
            }

            public int Tam(Tamanho t, int pos)
            {
                if (Bit(t.Escolha, 0) == 0) return Arvore(t.Baixo[pos], 3);
                if (Bit(t.Escolha, 1) == 0) return 8 + Arvore(t.Medio[pos], 3);
                return 16 + Arvore(t.Alto, 8);
            }
        }

        // primeiro byte = lc + 9 * (lp + 5 * pb), como no cabecalho .lzma
        public static byte[] Soltar(byte[] dados, int tam)
        {
            int prop = dados[0], lc = prop % 9, lp = prop / 9 % 5, pb = prop / 45;
            var r = new Leitor { D = dados, I = 1 };
            r.Iniciar();
            var o = new byte[tam];
            var lit = Novo(0x300 << (lc + lp));
            ushort[] eRep = Novo(12), g0 = Novo(12), g1 = Novo(12), g2 = Novo(12), eMatch = Novo(192), rep0 = Novo(192), espec = Novo(128), alinha = Novo(16);
            var fenda = new ushort[4][];
            for (int i = 0; i < 4; i++) fenda[i] = Novo(64);
            Tamanho tm = new Tamanho(), tr = new Tamanho();
            int est = 0, d0 = 0, d1 = 0, d2 = 0, d3 = 0, n = 0, mPos = (1 << pb) - 1, mLit = (1 << lp) - 1;
            while (n < tam)
            {
                int ps = n & mPos;
                if (r.Bit(eMatch, (est << 4) + ps) == 0)
                {
                    int ant = n > 0 ? o[n - 1] : 0, ini = 0x300 * (((n & mLit) << lc) + (ant >> (8 - lc))), s = 1;
                    if (est >= 7)
                    {
                        int mb = o[n - d0 - 1];
                        do
                        {
                            int x = mb >> 7 & 1; mb <<= 1;
                            int b = r.Bit(lit, ini + ((1 + x) << 8) + s);
                            s = s << 1 | b;
                            if (x != b) break;
                        } while (s < 0x100);
                    }
                    while (s < 0x100) s = s << 1 | r.Bit(lit, ini + s);
                    o[n++] = (byte)s;
                    est = est < 4 ? 0 : est < 10 ? est - 3 : est - 6;
                    continue;
                }
                int len;
                if (r.Bit(eRep, est) != 0)
                {
                    if (r.Bit(g0, est) == 0)
                    {
                        if (r.Bit(rep0, (est << 4) + ps) == 0) { est = est < 7 ? 9 : 11; o[n] = o[n - d0 - 1]; n++; continue; }
                    }
                    else
                    {
                        int d;
                        if (r.Bit(g1, est) == 0) d = d1;
                        else { if (r.Bit(g2, est) == 0) d = d2; else { d = d3; d3 = d2; } d2 = d1; }
                        d1 = d0; d0 = d;
                    }
                    len = r.Tam(tr, ps);
                    est = est < 7 ? 8 : 11;
                }
                else
                {
                    d3 = d2; d2 = d1; d1 = d0;
                    len = r.Tam(tm, ps);
                    est = est < 7 ? 7 : 10;
                    int f = r.Arvore(fenda[Math.Min(len, 3)], 6);
                    if (f < 4) d0 = f;
                    else
                    {
                        int q = (f >> 1) - 1;
                        d0 = (2 | f & 1) << q;
                        if (f < 14) d0 += r.Inversa(espec, d0 - f, q);
                        else { d0 += r.Diretos(q - 4) << 4; d0 += r.Inversa(alinha, 0, 4); }
                    }
                }
                len += 2;
                if (d0 < 0 || d0 >= n || n + len > tam) throw new InvalidDataException("lzma");
                for (int c = n - d0 - 1; len > 0; len--) o[n++] = o[c++];
            }
            return o;
        }
    }

    // Os bytes novos do mod, em blocos compactados dentro do .exe. Solta alguns blocos adiante, em paralelo.
    class Novos : IDisposable
    {
        readonly Stream s;
        readonly BinaryReader r;
        readonly Queue<Task<byte[]>> fila = new Queue<Task<byte[]>>();
        readonly int adiante = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 1));
        int faltam, p;
        byte[] atual = new byte[0];

        public Novos()
        {
            s = Assembly.GetExecutingAssembly().GetManifestResourceStream("novos.bin");
            r = new BinaryReader(s);
            faltam = r.ReadInt32();
        }

        void Encher()
        {
            while (fila.Count < adiante && faltam > 0)
            {
                faltam--;
                int c = r.ReadInt32(), u = r.ReadInt32();
                var d = r.ReadBytes(c);
                fila.Enqueue(Task.Factory.StartNew(delegate { return Lzma.Soltar(d, u); }));
            }
        }

        public void Copiar(byte[] saida, int pos, int n)
        {
            while (n > 0)
            {
                if (p == atual.Length)
                {
                    Encher();
                    if (fila.Count == 0) throw new InvalidDataException("novos");
                    try { atual = fila.Dequeue().Result; }
                    catch (AggregateException ex) { throw new InvalidDataException("novos", ex.InnerException); }
                    p = 0;
                    Encher();
                }
                int k = Math.Min(n, atual.Length - p);
                Buffer.BlockCopy(atual, p, saida, pos, k);
                p += k; pos += k; n -= k;
            }
        }

        public void Dispose() { s.Dispose(); }
    }

    // ------------------------------------------------------------------ .pak do jogo (Unreal, versao 9), so leitura

    class PakDoJogo : IDisposable
    {
        class Entrada { public long Pos, Tam; public uint Metodo; public long[] Blocos; public byte[] Sha; }

        readonly FileStream f;
        readonly BinaryReader r;
        readonly Dictionary<string, Entrada> achados = new Dictionary<string, Entrada>();

        public PakDoJogo(string arq, ICollection<string> quero)
        {
            f = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                r = new BinaryReader(f);
                int fim = (int)Math.Min(300, f.Length);
                f.Seek(-fim, SeekOrigin.End);
                var t = r.ReadBytes(fim);
                int i = t.Length - 44;
                while (i >= 0 && BitConverter.ToUInt32(t, i) != 0x5A6F12E1) i--;
                if (i < 0 || BitConverter.ToUInt32(t, i + 4) != 9) throw new InvalidDataException("pak");
                long pos = BitConverter.ToInt64(t, i + 8), tam = BitConverter.ToInt64(t, i + 16);
                if (pos < 0 || tam <= 0 || tam > 200000000 || pos + tam > f.Length) throw new InvalidDataException("indice");
                ShaIndice = new byte[20];
                Buffer.BlockCopy(t, i + 24, ShaIndice, 0, 20);
                f.Seek(pos, SeekOrigin.Begin);
                using (var b = new BinaryReader(new MemoryStream(r.ReadBytes((int)tam))))
                {
                    string raiz = Str(b);
                    uint n = b.ReadUInt32();
                    while (n-- > 0)
                    {
                        string nome = raiz + Str(b);
                        var e = new Entrada();
                        e.Pos = b.ReadInt64();
                        b.ReadInt64();
                        e.Tam = b.ReadInt64();
                        e.Metodo = b.ReadUInt32();
                        e.Sha = b.ReadBytes(20);
                        if (e.Metodo != 0)
                        {
                            e.Blocos = new long[checked(b.ReadInt32() * 2)];
                            for (int k = 0; k < e.Blocos.Length; k++) e.Blocos[k] = b.ReadInt64();
                        }
                        b.ReadBytes(5);
                        if (quero.Contains(nome)) achados[nome] = e;
                    }
                }
            }
            catch { f.Dispose(); throw; }
        }

        static string Str(BinaryReader b)
        {
            int n = b.ReadInt32();
            return (n < 0 ? Encoding.Unicode.GetString(b.ReadBytes(checked(-n * 2))) : Encoding.ASCII.GetString(b.ReadBytes(n))).TrimEnd('\0');
        }

        public byte[] ShaIndice { get; private set; }
        public int Achados { get { return achados.Count; } }
        public byte[] Sha(string nome) { Entrada e; return achados.TryGetValue(nome, out e) ? e.Sha : null; }

        // null = nao existe
        public byte[] Ler(string nome)
        {
            Entrada e;
            if (!achados.TryGetValue(nome, out e)) return null;
            if (e.Metodo == 0) { f.Seek(e.Pos + 53, SeekOrigin.Begin); return r.ReadBytes(checked((int)e.Tam)); }
            var o = new byte[checked((int)e.Tam)];
            int n = 0;
            for (int k = 0; k < e.Blocos.Length; k += 2)
            {
                f.Seek(e.Pos + e.Blocos[k] + 2, SeekOrigin.Begin);      // pula o cabecalho do zlib
                var c = r.ReadBytes(checked((int)(e.Blocos[k + 1] - e.Blocos[k] - 2)));
                using (var z = new DeflateStream(new MemoryStream(c), CompressionMode.Decompress))
                {
                    int q;
                    while (n < o.Length && (q = z.Read(o, n, o.Length - n)) > 0) n += q;
                }
            }
            if (n != o.Length) throw new InvalidDataException(nome);
            return o;
        }

        public void Dispose() { f.Dispose(); }
    }

    // ------------------------------------------------------------------ instalacao

    class ErroMod : Exception
    {
        public readonly string Detalhe;
        public ErroMod(string m) : base(m) { }
        public ErroMod(string m, string detalhe) : base(m) { Detalhe = detalhe; }
    }

    // o arquivo do jogo nao e o que o mod conhece: a saida e verificar a integridade na Steam
    class ErroJogo : ErroMod
    {
        public ErroJogo(string m, string detalhe) : base(m, detalhe) { }
    }

    // a moto ainda esta na garagem: tirar o mod agora pode estragar o save
    class ErroGaragem : ErroMod
    {
        public ErroGaragem(string m) : base(m) { }
    }

    enum Estado { NaoEncontrado, Pronto, Instalado, FaltaZontes, OutraVersaoDoMod, ArquivoDeOutro, JogoMudou, VersaoDiferente }

    // o que ha do mod da Zontes 350E na pasta: sozinha, com as listas das duas motos ou uma versao que este instalador nao conhece
    enum Zontes { Nao, So, ComNmax, OutraVersao }

    class Analise
    {
        public Zontes Zontes;
        public string ArqZontes;
        public Estado Estado;
        public string Detalhe;
        public string OutroMod;     // .pak de terceiros que mexe nos mesmos arquivos
    }

    // O mod e um arquivo so, a mais, na pasta Paks. Nenhum arquivo do jogo e alterado.
    static class Motor
    {
        public const string Exe = "ride4.exe";
        const string Paks = @"ride4\Content\Paks";
        const string PakBase = "pakchunk0-WindowsNoEditor_0_P.pak";
        public static string PastaSaves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Ride4\Saved\SaveGames");
        public static bool IgnorarJogoAberto;       // so nos testes

        public static byte[] Sha(byte[] d)
        {
            using (var h = SHA256.Create()) return h.ComputeHash(d);
        }

        static bool Igual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static int Varint(byte[] b, ref int p)
        {
            int v = 0, desl = 0;
            while (true)
            {
                byte x = b[p++];
                v |= (x & 0x7F) << desl;
                if ((x & 0x80) == 0) return v;
                desl += 7;
            }
        }

        static string NoPaks(string pasta, string nome) { return Path.Combine(pasta, Paks, nome); }
        static string ArqMod(string pasta, Pacote pac) { return NoPaks(pasta, pac.Pak); }

        public static bool JogoValido(string pasta)
        {
            return !string.IsNullOrEmpty(pasta) && File.Exists(Path.Combine(pasta, Exe)) && File.Exists(NoPaks(pasta, PakBase));
        }

        public static bool JogoAberto()
        {
            if (IgnorarJogoAberto) return false;
            return Process.GetProcessesByName("ride4-Win64-Shipping").Length > 0 || Process.GetProcessesByName("ride4").Length > 0;
        }

        static string Reg(RegistryKey raiz, string chave, string valor)
        {
            try
            {
                using (var k = raiz.OpenSubKey(chave))
                {
                    if (k == null) return null;
                    var v = k.GetValue(valor) as string;
                    return string.IsNullOrEmpty(v) ? null : v;
                }
            }
            catch { return null; }
        }

        public static string AcharJogo()
        {
            var cands = new List<string>();
            cands.Add(AppDomain.CurrentDomain.BaseDirectory);
            string[] uninst = {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1259980",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1259980" };
            foreach (var u in uninst)
            {
                var loc = Reg(Registry.LocalMachine, u, "InstallLocation");
                if (loc != null) cands.Add(loc);
            }
            var raizes = new List<string>();
            foreach (var r in new[] {
                Reg(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
                Reg(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
                Reg(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath") })
                if (r != null) raizes.Add(r.Replace('/', '\\'));
            foreach (var raiz in raizes)
            {
                cands.Add(Path.Combine(raiz, @"steamapps\common\RIDE 4"));
                var vdf = Path.Combine(raiz, @"steamapps\libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                try
                {
                    foreach (var linha in File.ReadAllLines(vdf))
                    {
                        var m = Regex.Match(linha, "^\\s*\"(?:path|\\d+)\"\\s+\"(.+?)\"\\s*$");
                        if (m.Success && m.Groups[1].Value.Contains(":"))
                            cands.Add(Path.Combine(m.Groups[1].Value.Replace("\\\\", "\\"), @"steamapps\common\RIDE 4"));
                    }
                }
                catch { }
            }
            foreach (var c in cands)
                if (JogoValido(c)) return Path.GetFullPath(c).TrimEnd('\\');
            return null;
        }

        // aceita a pasta do jogo, uma pasta acima dela (biblioteca da Steam) ou uma de dentro (ate a Paks)
        public static string Normalizar(string escolhida)
        {
            foreach (var sub in new[] { "", "RIDE 4", @"common\RIDE 4", @"steamapps\common\RIDE 4", "..", @"..\..", @"..\..\.." })
            {
                var c = Path.Combine(escolhida, sub);
                if (JogoValido(c)) return Path.GetFullPath(c).TrimEnd('\\');
            }
            return null;
        }

        // .pak estragado, cortado ou de outro formato
        static bool Ilegivel(Exception ex)
        {
            return ex is InvalidDataException || ex is EndOfStreamException || ex is FileNotFoundException || ex is OverflowException || ex is ArgumentException;
        }

        // abre os .pak do jogo e passa por todas as fontes, na ordem; devolve o nome do primeiro arquivo que nao bate
        static string Percorrer(string pasta, Pacote pac, Func<PakDoJogo, Fonte, int, bool> cada)
        {
            string onde = PakBase;
            try
            {
                foreach (var nomePak in pac.Fontes.Select(x => x.Pak).Distinct())
                {
                    onde = nomePak;
                    var daqui = pac.Fontes.Where(x => x.Pak == nomePak).ToList();
                    using (var pak = new PakDoJogo(NoPaks(pasta, nomePak), new HashSet<string>(daqui.Select(x => x.Nome))))
                        foreach (var x in daqui)
                        {
                            onde = Path.GetFileName(x.Nome);
                            if (!cada(pak, x, pac.Fontes.IndexOf(x))) return onde;
                        }
                }
            }
            catch (Exception ex) { if (Ilegivel(ex)) return onde; throw; }
            return null;
        }

        // conferencia rapida, pelo hash que o proprio .pak guarda de cada arquivo
        static string Diferente(string pasta, Pacote pac)
        {
            return Percorrer(pasta, pac, (pak, x, i) => Igual(pak.Sha(x.Nome), x.Indice));
        }

        const string AvisoDeOutro = "Já existe na pasta Paks um arquivo com o nome deste mod, mas ele não é deste mod. "
            + "Não mexi nele. Se não precisar dele, apague ou mude o nome e tente de novo.";

        // qualquer versao deste mod tem o chassi 677 dentro; devolve null se o arquivo nao for do mod
        static byte[] IndiceDoMod(string arq, Pacote pac)
        {
            try
            {
                using (var pak = new PakDoJogo(arq, new[] { pac.Marca })) return pak.Achados == 1 ? pak.ShaIndice : null;
            }
            catch (Exception ex) { if (Ilegivel(ex)) return null; throw; }
        }

        // passa pelos .pak que nao sao do jogo nem deste mod: acha a Zontes e avisa de quem mexe nas mesmas listas
        static void OlharOutros(string pasta, Pacote pac, Analise a)
        {
            var quero = new HashSet<string>(pac.Trocados) { pac.MarcaZontes };
            foreach (var arq in Directory.GetFiles(Path.Combine(pasta, Paks), "*.pak"))
            {
                var nome = Path.GetFileName(arq);
                if (nome.StartsWith("pakchunk", StringComparison.OrdinalIgnoreCase) || nome.Equals(pac.Pak, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (var pak = new PakDoJogo(arq, quero))
                    {
                        if (pak.Sha(pac.MarcaZontes) != null)
                        {
                            long tam = new FileInfo(arq).Length;
                            a.ArqZontes = arq;
                            a.Zontes = Igual(pak.ShaIndice, pac.Entra.Indice) && tam == pac.Entra.Tam ? Zontes.So
                                : Igual(pak.ShaIndice, pac.Sai.Indice) && tam == pac.Sai.Tam ? Zontes.ComNmax : Zontes.OutraVersao;
                        }
                        else if (pak.Achados > 0) a.OutroMod = a.OutroMod ?? nome;
                    }
                }
                catch (Exception ex) { if (!Ilegivel(ex) && !(ex is IOException) && !(ex is UnauthorizedAccessException)) throw; }
            }
        }

        public static Analise Analisar(string pasta, Pacote pac)
        {
            var a = new Analise();
            if (!JogoValido(pasta)) { a.Estado = Estado.NaoEncontrado; return a; }
            a.Detalhe = Diferente(pasta, pac);
            OlharOutros(pasta, pac, a);
            var arq = ArqMod(pasta, pac);
            bool tem = File.Exists(arq);
            var ind = tem ? IndiceDoMod(arq, pac) : null;
            if (tem && ind == null) a.Estado = Estado.ArquivoDeOutro;
            else if (a.Detalhe != null) a.Estado = tem ? Estado.JogoMudou : Estado.VersaoDiferente;
            else if (!tem) a.Estado = Estado.Pronto;
            else if (!Igual(ind, pac.ShaIndice) || new FileInfo(arq).Length != pac.Tam) a.Estado = Estado.OutraVersaoDoMod;
            else a.Estado = a.Zontes == Zontes.So ? Estado.FaltaZontes : Estado.Instalado;
            return a;
        }

        static byte[] Montar(byte[][] partes, Pacote pac, Action<double> prog)
        {
            var ini = new int[partes.Length];
            for (int i = 1; i < partes.Length; i++) ini[i] = ini[i - 1] + partes[i - 1].Length;
            var o = new byte[pac.Tam];
            var ops = Lzma.Soltar(pac.Ops, pac.TamOps);
            int n = 0, k = 0, pneu = 0, aviso = 0;
            using (var novos = new Novos())
                while (k < ops.Length)
                {
                    byte tag = ops[k++];
                    if (tag == 0) { int t = Varint(ops, ref k); novos.Copiar(o, n, t); n += t; }
                    else if (tag == 3) { var q = pac.Pneus[pneu++]; q.Calcular(partes[q.Fonte], o, n); n += 12 * q.N; }
                    else
                    {
                        int pos = Varint(ops, ref k), t = Varint(ops, ref k);
                        if (tag == 2) Buffer.BlockCopy(o, pos, o, n, t);
                        else
                        {
                            int j = Array.BinarySearch(ini, pos);
                            if (j < 0) j = ~j - 1;
                            Buffer.BlockCopy(partes[j], pos - ini[j], o, n, t);
                        }
                        n += t;
                    }
                    if (n - aviso > 4000000) { aviso = n; prog((double)n / pac.Tam); }
                }
            if (n != pac.Tam) throw new InvalidDataException("tamanho");
            return o;
        }

        public static void Instalar(string pasta, Pacote pac, Action<double, string> prog)
        {
            if (JogoAberto()) throw new ErroMod("Feche o RIDE 4 antes de instalar.");
            if (!JogoValido(pasta)) throw new ErroMod("O RIDE 4 não está nessa pasta.");
            var arq = ArqMod(pasta, pac);
            if (File.Exists(arq) && IndiceDoMod(arq, pac) == null) throw new ErroMod(AvisoDeOutro);
            var antes = Analisar(pasta, pac);
            if (antes.Estado == Estado.FaltaZontes)     // a NMAX ja esta certa: falta so a lista da Zontes
            {
                AcertarZontes(antes.ArqZontes, pac.Entra, v => prog(v, "Acertando a lista de motos com a Zontes"));
                prog(1, "Pronto!");
                return;
            }
            bool comZontes = antes.Zontes == Zontes.So;
            Espaco(pasta, (long)pac.Tam + (comZontes ? pac.Entra.TamNovo : 0));

            prog(0.02, "Lendo os arquivos do jogo");
            var partes = new byte[pac.Fontes.Count][];
            string dif;
            byte[] res;
            try
            {
                int lidos = 0;
                dif = Percorrer(pasta, pac, delegate (PakDoJogo pak, Fonte x, int i)
                {
                    var d = pak.Ler(x.Nome);
                    if (d == null || !Igual(Sha(d), x.Sha)) return false;
                    partes[i] = d;
                    prog(0.02 + 0.28 * ++lidos / partes.Length, "Lendo os arquivos do jogo");
                    return true;
                });
                if (dif != null) throw new ErroJogo("Um arquivo do jogo não é da versão que o mod conhece. "
                    + "Na Steam, verifique a integridade dos arquivos e tente de novo.", dif);
                try
                {
                    res = Montar(partes, pac, v => prog(0.3 + 0.4 * v, "Montando a moto"));
                    partes = null;
                    prog(0.72, "Conferindo");
                    if (!Igual(Sha(res), pac.ShaPak)) throw new InvalidDataException("hash");
                }
                catch (InvalidDataException) { throw new ErroMod("Não consegui montar o mod. Baixe o instalador de novo."); }
                catch (IndexOutOfRangeException) { throw new ErroMod("Não consegui montar o mod. Baixe o instalador de novo."); }
            }
            catch (OutOfMemoryException) { throw new ErroMod("Faltou memória para montar o mod. Feche outros programas e tente de novo."); }

            prog(0.76, "Guardando uma cópia do seu save");
            CopiarSaves(pac);
            var tmp = arq + ".tmp";     // o jogo so le .pak: se faltar luz no meio, ele ignora o arquivo pela metade
            var velho = arq + ".antigo";
            try
            {
                using (var g = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                    for (int i = 0; i < res.Length; i += 8 << 20)
                    {
                        g.Write(res, i, Math.Min(8 << 20, res.Length - i));
                        prog(0.78 + 0.14 * i / res.Length, "Gravando na pasta do jogo");
                    }
                res = null;
                prog(0.93, "Conferindo o que foi gravado");
                using (var g = File.OpenRead(tmp)) using (var h = SHA256.Create())
                    if (!Igual(h.ComputeHash(g), pac.ShaPak)) throw new ErroMod("O arquivo foi gravado com defeito. Confira o disco do jogo e tente de novo.");
                bool tinha = File.Exists(arq);
                if (tinha)
                {
                    if (File.Exists(velho)) File.Delete(velho);
                    File.Move(arq, velho);
                }
                try { File.Move(tmp, arq); }
                catch { if (tinha) File.Move(velho, arq); throw; }      // nao deu: a versao anterior volta para o lugar
            }
            finally { Limpar(tmp); }
            Limpar(velho);
            if (comZontes)
            {
                try { AcertarZontes(antes.ArqZontes, pac.Entra, v => prog(0.95 + 0.05 * v, "Acertando a lista de motos com a Zontes")); }
                catch (IOException ex) { throw new ErroMod("A NMAX foi instalada, mas não consegui acertar a lista da Zontes: " + ex.Message); }
            }
            prog(1, "Pronto!");
        }

        static void Espaco(string pasta, long quanto)
        {
            long livre = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(pasta))).AvailableFreeSpace;
            if (livre < quanto + 50000000L)
                throw new ErroMod("Falta espaço no disco do jogo. O mod precisa de " + (quanto / 1000000 + 50) + " MB livres.");
        }

        // As duas motos trocam as mesmas listas do jogo, e vale a da Zontes, que carrega por ultimo. Aqui a lista dela
        // passa a ter a NMAX (ou deixa de ter). O resultado e igual, byte por byte, ao que o instalador da Zontes gera.
        static void AcertarZontes(string arq, Ajuste j, Action<double> prog)
        {
            Espaco(Path.GetDirectoryName(arq), j.TamNovo);
            string tmp = arq + ".tmp", velho = arq + ".antigo";
            try
            {
                try
                {
                    using (var f = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var g = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                    {
                        var listas = MontarListas(f, j);
                        var b = new byte[8 << 20];
                        long feito = 0;
                        foreach (var x in j.Ordem)
                        {
                            if (x[0] == 1) { g.Write(listas, x[1], x[2]); feito += x[2]; continue; }
                            f.Seek(x[1], SeekOrigin.Begin);
                            for (int falta = x[2]; falta > 0; )
                            {
                                int n = f.Read(b, 0, Math.Min(b.Length, falta));
                                if (n <= 0) throw new EndOfStreamException();
                                g.Write(b, 0, n);
                                falta -= n; feito += n;
                                prog(0.7 * feito / j.TamNovo);
                            }
                        }
                    }
                    prog(0.72);
                    using (var g = File.OpenRead(tmp)) using (var h = SHA256.Create())
                        if (!Igual(h.ComputeHash(g), j.ShaNovo)) throw new InvalidDataException("hash");
                }
                catch (Exception ex)
                {
                    if (!Ilegivel(ex) && !(ex is IndexOutOfRangeException)) throw;
                    throw new ErroMod("O arquivo da Zontes está com defeito. Abra o instalador da Zontes, clique em Reinstalar e depois abra este de novo.");
                }
                if (File.Exists(velho)) File.Delete(velho);
                File.Move(arq, velho);
                try { File.Move(tmp, arq); }
                catch { File.Move(velho, arq); throw; }
            }
            finally { Limpar(tmp); }
            Limpar(velho);
            prog(1);
        }

        static byte[] MontarListas(FileStream f, Ajuste j)
        {
            var a = new byte[j.Trechos.Sum(x => x[1])];
            int n = 0, k = 0, l = 0;
            foreach (var x in j.Trechos)
            {
                f.Seek(x[0], SeekOrigin.Begin);
                for (int falta = x[1]; falta > 0; )
                {
                    int q = f.Read(a, n, falta);
                    if (q <= 0) throw new EndOfStreamException();
                    n += q; falta -= q;
                }
            }
            byte[] ops = Lzma.Soltar(j.Ops, j.TamOps), lit = Lzma.Soltar(j.Lit, j.TamLit), o = new byte[j.TamListas];
            n = 0;
            while (k < ops.Length)
            {
                byte tag = ops[k++];
                int pos = tag == 0 ? l : Varint(ops, ref k), t = Varint(ops, ref k);
                Buffer.BlockCopy(tag == 0 ? lit : tag == 1 ? a : o, pos, o, n, t);
                if (tag == 0) l += t;
                n += t;
            }
            if (n != o.Length) throw new InvalidDataException("tamanho");
            return o;
        }

        // sobra que nao atrapalha o jogo (ele so le .pak): se nao der para apagar agora, sai na proxima vez
        static void Limpar(string arq)
        {
            try { if (File.Exists(arq)) File.Delete(arq); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // copia unica, de antes da NMAX: nao troca a que ja existe nem copia um save que ja tem a moto
        static void CopiarSaves(Pacote pac)
        {
            try
            {
                var destino = PastaSaves + "-antes-da-NMAX";
                if (!Directory.Exists(PastaSaves) || Directory.Exists(destino) || SaveComAMoto(pac) != null) return;
                var meio = destino + ".tmp";        // so vira a copia de verdade quando estiver completa
                foreach (var f in Directory.GetFiles(PastaSaves, "*", SearchOption.AllDirectories))
                {
                    var d = meio + f.Substring(PastaSaves.Length);
                    Directory.CreateDirectory(Path.GetDirectoryName(d));
                    File.Copy(f, d, true);
                }
                if (Directory.Exists(meio)) Directory.Move(meio, destino);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException) && !(ex is UnauthorizedAccessException)) throw;
                throw new ErroMod("Não consegui copiar o seu save antes de instalar. Confira o espaço livre no disco do Windows e tente de novo.");
            }
        }

        // nome do save que ainda usa a NMAX, ou null
        static string SaveComAMoto(Pacote pac)
        {
            if (!Directory.Exists(PastaSaves)) return null;
            var latin = Encoding.GetEncoding(28591);
            string curta = latin.GetString(Encoding.ASCII.GetBytes(pac.ChaveSave)), longa = latin.GetString(Encoding.Unicode.GetBytes(pac.ChaveSave));
            foreach (var f in Directory.GetFiles(PastaSaves, "*.sav", SearchOption.AllDirectories))
            {
                var t = latin.GetString(File.ReadAllBytes(f));
                if (t.IndexOf(curta, StringComparison.Ordinal) >= 0 || t.IndexOf(longa, StringComparison.Ordinal) >= 0) return Path.GetFileName(f);
            }
            return null;
        }

        public static void Desinstalar(string pasta, Pacote pac, bool mesmoAssim, Action<double, string> prog)
        {
            if (JogoAberto()) throw new ErroMod("Feche o RIDE 4 antes de desinstalar.");
            var arq = ArqMod(pasta, pac);
            if (!File.Exists(arq)) throw new ErroMod("O mod não está instalado nesta pasta.");
            if (IndiceDoMod(arq, pac) == null) throw new ErroMod(AvisoDeOutro);
            prog(0.3, "Olhando o seu save");
            if (!mesmoAssim && SaveComAMoto(pac) != null)
                throw new ErroGaragem("A NMAX ainda está na sua garagem. Venda a moto no jogo, saia dele e desinstale. Sem o mod, o save com a moto pode não abrir direito.");
            // primeiro a lista da Zontes: ela nao pode ficar com uma moto que ja saiu do jogo
            var a = Analisar(pasta, pac);
            if (a.Zontes == Zontes.ComNmax) AcertarZontes(a.ArqZontes, pac.Sai, v => prog(0.35 + 0.5 * v, "Acertando a lista de motos com a Zontes"));
            prog(0.9, "Removendo o mod");
            File.Delete(arq);
            Limpar(arq + ".antigo");
            Limpar(arq + ".tmp");
            prog(1, "Pronto!");
        }
    }

    // ------------------------------------------------------------------ visual

    // Cores tiradas do RIDE 4: o ciano do 4 do logo e o preto-azulado da capa.
    // Em Alto Contraste, tudo vira cor do sistema.
    static class Tema
    {
        public static bool AltoContraste;
        public static Color Fundo, Texto, Suave, Discreto, Trilho, Destaque, DestaqueHover, DestaquePressionado, TextoPrimario,
            Face, FaceHover, BordaFace, BordaPainel, PainelCima, PainelBaixo, Foco, Ok, Aviso, Erro, Desligado,
            TextoDesligado, BarraIni, BarraFim;

        static Color C(int rgb) { return Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        public static void Carregar(bool forcarAltoContraste)
        {
            AltoContraste = forcarAltoContraste || SystemInformation.HighContrast;
            if (AltoContraste)
            {
                Fundo = PainelCima = PainelBaixo = SystemColors.Window;
                Texto = Suave = Discreto = Ok = Aviso = Erro = SystemColors.WindowText;
                Trilho = BordaPainel = BordaFace = SystemColors.WindowText;
                Destaque = DestaqueHover = DestaquePressionado = BarraIni = BarraFim = SystemColors.Highlight;
                TextoPrimario = SystemColors.HighlightText;
                Face = FaceHover = SystemColors.ButtonFace;
                Foco = SystemColors.Highlight;
                Desligado = SystemColors.ButtonFace;
                TextoDesligado = SystemColors.GrayText;
                return;
            }
            Fundo = C(0x050B14);
            Texto = C(0xFFFFFF);
            Suave = C(0xBDCBDC);
            Discreto = C(0x8FA3BA);
            Trilho = C(0x1C2C40);
            Destaque = C(0x00A5E0);
            DestaqueHover = C(0x33BDF0);
            DestaquePressionado = C(0x0088BC);
            TextoPrimario = C(0x02101C);
            Face = C(0x122033);
            FaceHover = C(0x1C3450);
            BordaFace = C(0x6F88A5);
            BordaPainel = C(0x2B4361);
            PainelCima = C(0x0E1A2A);
            PainelBaixo = C(0x0A1320);
            Foco = C(0xFFFFFF);
            Ok = C(0x42DCA0);
            Aviso = C(0xF4A012);
            Erro = C(0xFF6F7D);
            Desligado = C(0x1A2738);
            TextoDesligado = C(0x8194AB);
            BarraIni = C(0x0074B8);
            BarraFim = C(0x33BDF0);
        }

        public static Color Mistura(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static HashSet<string> instaladas;

        public static Font Fonte(string familia, float px, string reserva)
        {
            if (instaladas == null)
            {
                instaladas = new HashSet<string>();
                foreach (var f in FontFamily.Families) instaladas.Add(f.Name);
            }
            return new Font(instaladas.Contains(familia) ? familia : reserva, px, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static GraphicsPath Arredondado(RectangleF r, float raio)
        {
            var g = new GraphicsPath();
            float d = Math.Min(raio * 2, Math.Min(r.Width, r.Height));
            g.AddArc(r.X, r.Y, d, d, 180, 90);
            g.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            g.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            g.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            g.CloseFigure();
            return g;
        }

        // a inclinação das letras do logo
        public static GraphicsPath Inclinado(RectangleF r, float inc)
        {
            var g = new GraphicsPath();
            g.AddPolygon(new[] { new PointF(r.X + inc, r.Y), new PointF(r.Right, r.Y),
                new PointF(r.Right - inc, r.Bottom), new PointF(r.X, r.Bottom) });
            return g;
        }

        public static bool Animar { get { return SystemInformation.UIEffectsEnabled && !AltoContraste; } }
    }

    // Os controles não têm fundo próprio: pedem à janela para pintar o que está atrás deles.
    interface IFundo
    {
        void PintarFundoDe(Control c, Graphics g);
    }

    static class Camada
    {
        public static void Pintar(Control c, Graphics g)
        {
            var f = c.Parent as IFundo;
            if (f != null) f.PintarFundoDe(c, g);
            else using (var b = new SolidBrush(Tema.Fundo)) g.FillRectangle(b, c.ClientRectangle);
        }
    }

    enum Estilo { Primario, Secundario, Pequeno }

    class Botao : Control
    {
        float s = 1;
        readonly Estilo estilo;
        float t, alvo;
        bool pressionado;
        readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer();

        public Botao(string texto, Estilo e)
        {
            estilo = e;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            Text = texto;
            relogio.Interval = 15;
            relogio.Tick += delegate
            {
                float passo = 15f / 150f;
                t = t < alvo ? Math.Min(alvo, t + passo) : Math.Max(alvo, t - passo);
                if (t == alvo) relogio.Stop();
                Invalidate();
            };
        }

        public void Escalar(float escala)
        {
            s = escala;
            var antiga = Font;
            float px = estilo == Estilo.Primario ? 21 : estilo == Estilo.Secundario ? 19 : 16;
            Font = Tema.Fonte("Bahnschrift SemiBold Condensed", px * s, "Segoe UI Semibold");
            if (antiga != null && antiga != Control.DefaultFont) antiga.Dispose();
        }

        void Hover(bool sim)
        {
            alvo = sim ? 1 : 0;
            if (Tema.Animar) relogio.Start(); else { t = alvo; Invalidate(); }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            AccessibleName = Text.Replace("&", "");
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { Hover(true); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover(false); pressionado = false; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressionado = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressionado = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); }
            base.OnKeyDown(e);
        }

        // Alt + letra sublinhada
        protected override bool ProcessMnemonic(char c)
        {
            if (CanSelect && Enabled && Visible && IsMnemonic(c, Text)) { Focus(); OnClick(EventArgs.Empty); return true; }
            return false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Camada.Pintar(this, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float m = 4 * s;
            var corpo = new RectangleF(m, m, Width - 2 * m - 1, Height - 2 * m - 1);
            float inc = (Height - 2 * m) * 0.22f;
            Color fundo, texto, borda = Color.Empty;
            if (!Enabled)
            {
                fundo = Tema.Desligado;
                texto = Tema.TextoDesligado;
                if (Tema.AltoContraste) borda = Tema.TextoDesligado;
            }
            else if (estilo == Estilo.Primario)
            {
                fundo = pressionado ? Tema.DestaquePressionado : Tema.Mistura(Tema.Destaque, Tema.DestaqueHover, t);
                texto = Tema.TextoPrimario;
                if (Tema.AltoContraste) borda = Tema.TextoPrimario;
            }
            else
            {
                fundo = pressionado ? Tema.Face : Tema.Mistura(Tema.Face, Tema.FaceHover, t);
                texto = Tema.AltoContraste ? SystemColors.ControlText : Tema.Texto;
                borda = Tema.AltoContraste ? SystemColors.ControlText : Tema.Mistura(Tema.BordaFace, Tema.Foco, t);
            }
            using (var caminho = Tema.Inclinado(corpo, inc))
            {
                using (var b = new SolidBrush(fundo)) g.FillPath(b, caminho);
                if (borda != Color.Empty)
                    using (var p = new Pen(borda, 1.2f * s)) g.DrawPath(p, caminho);
            }
            if (Focused && ShowFocusCues)
                using (var anel = Tema.Inclinado(RectangleF.Inflate(corpo, -4f * s, -4f * s), inc * 0.84f))
                using (var p = new Pen(estilo == Estilo.Primario && !Tema.AltoContraste ? Tema.TextoPrimario : Tema.Foco, 2f * s)) g.DrawPath(p, anel);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(corpo), texto, flags);
        }

        protected override void Dispose(bool d) { if (d) relogio.Dispose(); base.Dispose(d); }
    }

    // Texto. É um Label para o Narrador saber ler e para anunciar mudanças (região viva).
    class Rotulo : Label
    {
        public TextFormatFlags Formato = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        public Rotulo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            UseMnemonic = false;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Camada.Pintar(this, e.Graphics);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, Formato);
        }

        public int Medir(int largura)
        {
            return TextRenderer.MeasureText(Text, Font, new Size(largura, int.MaxValue), Formato).Height;
        }

        public void Vivo(bool urgente)
        {
            try { DefinirVivo(this, urgente); }
            catch (MissingMethodException) { }
            catch (TypeLoadException) { }
        }

        public void Anunciar()
        {
            try { AnunciarAgora(this); }
            catch (MissingMethodException) { }
            catch (TypeLoadException) { }
            catch (InvalidOperationException) { }
        }

        // ficam separados para que um .NET sem esses recursos (anterior ao 4.8) só pule o anúncio
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void DefinirVivo(Label l, bool urgente)
        {
            l.LiveSetting = urgente ? System.Windows.Forms.Automation.AutomationLiveSetting.Assertive
                                    : System.Windows.Forms.Automation.AutomationLiveSetting.Polite;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void AnunciarAgora(Label l)
        {
            if (l.IsHandleCreated) l.AccessibilityObject.RaiseLiveRegionChanged();
        }
    }

    class Imagem : Control
    {
        Image original;
        Bitmap cache;
        public Color Anel = Color.Empty;
        public bool Placa;      // no Alto Contraste claro, o logo branco precisa de fundo escuro
        float s = 1;

        public Imagem(Image im, string nome)
        {
            original = im;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = nome;
        }

        public void Escalar(float escala) { s = escala; LimparCache(); }
        protected override void OnSizeChanged(EventArgs e) { LimparCache(); base.OnSizeChanged(e); }
        void LimparCache() { if (cache != null) { cache.Dispose(); cache = null; } Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Camada.Pintar(this, g);
            if (Width <= 0 || Height <= 0) return;
            if (Placa && Tema.AltoContraste) g.Clear(Color.Black);
            if (cache == null)
            {
                cache = new Bitmap(Width, Height);
                using (var cg = Graphics.FromImage(cache))
                {
                    cg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    cg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    cg.DrawImage(original, new Rectangle(0, 0, Width, Height));
                }
            }
            g.DrawImageUnscaled(cache, 0, 0);
            if (Anel != Color.Empty)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = new Pen(Anel, 2 * s)) g.DrawEllipse(p, s, s, Width - 2 * s - 1, Height - 2 * s - 1);
            }
        }

        protected override void Dispose(bool d) { if (d && cache != null) cache.Dispose(); base.Dispose(d); }
    }

    class Barra : Control
    {
        double valor;

        public double Valor
        {
            get { return valor; }
            set
            {
                valor = Math.Max(0, Math.Min(1, value));
                Invalidate();
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            }
        }

        public Barra()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            AccessibleName = "Progresso";
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acessivel(this); }

        class Acessivel : ControlAccessibleObject
        {
            readonly Barra b;
            public Acessivel(Barra dona) : base(dona) { b = dona; }
            public override AccessibleRole Role { get { return AccessibleRole.ProgressBar; } }
            public override string Value
            {
                get { return ((int)Math.Round(b.valor * 100)) + "%"; }
                set { }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Camada.Pintar(this, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var trilho = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var c = Tema.Arredondado(trilho, Height / 2f))
            using (var b = new SolidBrush(Tema.Trilho)) g.FillPath(b, c);
            if (valor <= 0) return;
            var cheio = new RectangleF(0, 0, Math.Max(Height, (float)(valor * (Width - 1))), Height - 1);
            using (var c = Tema.Arredondado(cheio, Height / 2f))
            using (var b = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Tema.BarraIni, Tema.BarraFim, 0f))
                g.FillPath(b, c);
        }
    }

    // Seletor de pasta do Windows moderno (o mesmo do Explorador), via COM.
    static class SeletorDePasta
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        class DialogoAbrir { }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string nome);
            void GetAttributes(uint mascara, out uint atributos);
            void Compare(IShellItem psi, uint dica, out int ordem);
        }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr dono);
            void SetFileTypes(uint n, IntPtr tipos);
            void SetFileTypeIndex(uint i);
            void GetFileTypeIndex(out uint i);
            void Advise(IntPtr eventos, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint opcoes);
            void GetOptions(out uint opcoes);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem psi);
            void GetCurrentSelection(out IShellItem psi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string nome);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string nome);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string titulo);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string texto);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string texto);
            void GetResult(out IShellItem psi);
            void AddPlace(IShellItem psi, int onde);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string ext);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filtro);
            void GetResults(out IntPtr itens);
            void GetSelectedItems(out IntPtr itens);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string caminho, IntPtr pbc, ref Guid riid, out IShellItem item);

        const uint PastaSo = 0x20, SoArquivos = 0x40, CaminhoExiste = 0x800;
        const uint CaminhoDoSistema = 0x80058000;
        const int Cancelado = unchecked((int)0x800704C7);

        static IFileOpenDialog Criar(string titulo, string inicial)
        {
            var d = (IFileOpenDialog)new DialogoAbrir();
            uint op;
            d.GetOptions(out op);
            d.SetOptions(op | PastaSo | SoArquivos | CaminhoExiste);
            d.SetTitle(titulo);
            d.SetOkButtonLabel("Escolher esta pasta");
            if (!string.IsNullOrEmpty(inicial) && Directory.Exists(inicial))
            {
                var iid = typeof(IShellItem).GUID;
                IShellItem item;
                SHCreateItemFromParsingName(inicial, IntPtr.Zero, ref iid, out item);
                d.SetFolder(item);
            }
            return d;
        }

        // null = cancelado
        public static string Escolher(IWin32Window dono, string titulo, string inicial)
        {
            IFileOpenDialog d;
            try { d = Criar(titulo, inicial); }
            catch (Exception) { return Antigo(dono, titulo, inicial); }
            int hr = d.Show(dono.Handle);
            if (hr == Cancelado) return null;
            if (hr != 0) return Antigo(dono, titulo, inicial);
            IShellItem r;
            d.GetResult(out r);
            string caminho;
            r.GetDisplayName(CaminhoDoSistema, out caminho);
            return caminho;
        }

        static string Antigo(IWin32Window dono, string titulo, string inicial)
        {
            using (var d = new FolderBrowserDialog())
            {
                d.Description = titulo;
                d.ShowNewFolderButton = false;
                if (!string.IsNullOrEmpty(inicial)) d.SelectedPath = inicial;
                return d.ShowDialog(dono) == DialogResult.OK ? d.SelectedPath : null;
            }
        }

        // teste sem abrir a janela: monta o diálogo e devolve as opções
        public static string Ensaiar(string inicial)
        {
            var d = Criar("teste", inicial);
            uint op;
            d.GetOptions(out op);
            Marshal.FinalReleaseComObject(d);
            return "opcoes=0x" + op.ToString("X");
        }
    }

    class Janela : Form, IFundo
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tamanho);
        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(Point p, uint flags);
        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr monitor, int tipo, out uint dpiX, out uint dpiY);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        // tamanho de projeto (pixels a 100%)
        const int Larg = 960, AltCapa = 310;
        float Alt = 880;   // altura de projeto; Posicionar() acerta pelo conteúdo
        const string SemPermissao = "O Windows não deixou mexer nessa pasta. Feche, clique com o botão direito no instalador e escolha Executar como administrador.";
        const string CaminhoSteam = "Na Steam: botão direito no RIDE 4 > Propriedades > Arquivos instalados > Verificar integridade.";

        const string ComoLigar = "No jogo, procure a Yamaha na loja de motos. A NMAX custa 0 créditos.";

        float s = 1;
        readonly float escalaForcada;
        readonly Pacote pac;
        readonly Image capa;
        Bitmap capaCache;
        string pasta;
        Analise analise;
        bool ocupado, barraAtiva;
        Color corPonto;
        Action principal;
        readonly HashSet<Control> ocultos = new HashSet<Control>();
        readonly List<Font> fontes = new List<Font>();

        readonly Imagem logo, avatar;
        readonly Rotulo lSub, lDesc, lRotuloPasta, lPasta, lStatus, lPasso, lNome, lTelegram, lArte, lRodape, lTitTrad, lTitStatus;
        readonly List<Rotulo> itensTrad = new List<Rotulo>(), itensStatus = new List<Rotulo>();
        float linhaDivisoria;
        readonly Botao bProcurar, bInstalar, bDesinstalar;
        readonly Barra barra;
        int altStatus;

        int X(float v) { return (int)Math.Round(v * s); }
        Rectangle R(float x, float y, float w, float h) { return new Rectangle(X(x), X(y), X(x + w) - X(x), X(y + h) - X(y)); }

        static Image Recurso(string nome)
        {
            using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
            using (var im = Image.FromStream(st)) return new Bitmap(im);
        }

        Rotulo NovoRotulo(Color cor)
        {
            var r = new Rotulo();
            r.ForeColor = cor;
            Controls.Add(r);
            return r;
        }

        public Janela(Pacote p, string pastaInicial, float escala)
        {
            pac = p;
            escalaForcada = escala;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Text = "RIDE 4 · Yamaha NMAX 160 ABS";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Tema.Fundo;
            AccessibleDescription = "Instalador do mod Yamaha NMAX 160 ABS para RIDE 4.";
            using (var ic = Assembly.GetExecutingAssembly().GetManifestResourceStream("icone.ico")) Icon = new Icon(ic);
            capa = Recurso("capa.jpg");

            // ordem de leitura do Narrador = ordem em que entram aqui
            logo = new Imagem(Recurso("logo.png"), "RIDE 4");
            logo.Placa = true;
            Controls.Add(logo);
            lSub = NovoRotulo(Tema.Texto);
            lSub.Text = "Yamaha NMAX 160 ABS";
            lDesc = NovoRotulo(Tema.Suave);
            lDesc.Text = "Este mod coloca a NMAX 160 ABS (2021/2024) no RIDE 4 como moto nova, com modelo 3D próprio. "
                + "Ela fica na loja da Yamaha, de graça, sem trocar nenhuma moto do jogo.";
            lRotuloPasta = NovoRotulo(Tema.Suave);
            lRotuloPasta.Text = "Pasta do jogo";
            lPasta = NovoRotulo(Tema.Texto);
            lPasta.Formato = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            bProcurar = new Botao("&PROCURAR…", Estilo.Pequeno);
            bProcurar.Click += delegate { Procurar(); };
            Controls.Add(bProcurar);
            lStatus = NovoRotulo(Tema.Texto);
            lStatus.Vivo(false);
            barra = new Barra();
            Controls.Add(barra);
            lPasso = NovoRotulo(Tema.Suave);
            bInstalar = new Botao("&INSTALAR MOD", Estilo.Primario);
            bInstalar.Click += delegate { if (principal != null) principal(); };
            Controls.Add(bInstalar);
            bDesinstalar = new Botao("&DESINSTALAR", Estilo.Secundario);
            bDesinstalar.Click += delegate { Executar(false); };
            Controls.Add(bDesinstalar);
            lTitTrad = NovoRotulo(Tema.Texto);
            lTitTrad.Text = "A moto";
            foreach (var t in new[] { "As oito cores vendidas no Brasil entre 2021 e 2024", "Motor de 155 cc, 15 cv e 131 kg",
                "Painel digital com velocidade e relógio funcionando" })
            { var r = NovoRotulo(Tema.Suave); r.Text = t; itensTrad.Add(r); }
            lTitStatus = NovoRotulo(Tema.Texto);
            lTitStatus.Text = "Opções na oficina, na peça de placa e setas";
            foreach (var t in new[] { "Bolha padrão ou estendida", "Protetor de carenagem dianteiro ou completo", "Com ou sem placa e setas" })
            { var r = NovoRotulo(Tema.Suave); r.Text = t; itensStatus.Add(r); }
            avatar = new Imagem(Recurso("avatar.png"), "Avatar de " + pac.Nome);
            Controls.Add(avatar);
            lNome = NovoRotulo(Tema.Texto);
            lNome.Text = "Mod: " + pac.Nome;
            lTelegram = NovoRotulo(Tema.Suave);
            lTelegram.Text = pac.Telegram + " no Telegram";
            lArte = NovoRotulo(Tema.Discreto);
            lArte.Text = "Avatar por " + pac.Arte;
            lRodape = NovoRotulo(Tema.Discreto);
            lRodape.Text = "Versão " + pac.Versao + ", só para jogar offline. Mod de fã pra fã, sem ligação com a Yamaha nem com a Milestone, dona do RIDE 4 e da sua arte.";
            bProcurar.TabIndex = 0; bInstalar.TabIndex = 1; bDesinstalar.TabIndex = 2;

            // escala pela tela onde a janela vai abrir
            var tela = Screen.FromPoint(Cursor.Position);
            s = Escala(DpiDaTela(tela), tela.WorkingArea);
            Dispor();
            Location = new Point(tela.WorkingArea.Left + (tela.WorkingArea.Width - Width) / 2,
                                 tela.WorkingArea.Top + (tela.WorkingArea.Height - Height) / 2);

            pasta = pastaInicial ?? Motor.AcharJogo();
            Atualizar();
            SystemEvents.UserPreferenceChanged += PreferenciaMudou;
        }

        static uint DpiDaTela(Screen tela)
        {
            try
            {
                var c = tela.Bounds;
                var mon = MonitorFromPoint(new Point(c.Left + c.Width / 2, c.Top + c.Height / 2), 2);
                uint dx, dy;
                if (GetDpiForMonitor(mon, 0, out dx, out dy) == 0) return dx;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) return (uint)g.DpiX;
        }

        // DPI da tela x "Tamanho do texto" do Windows, limitado ao que cabe na área útil
        float Escala(uint dpi, Rectangle area)
        {
            if (escalaForcada > 0) return escalaForcada;
            float texto = 1;
            try
            {
                var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100);
                if (v is int) texto = Math.Max(1f, Math.Min(2.25f, (int)v / 100f));
            }
            catch { }
            float desejada = dpi / 96f * texto;
            float molduraY = 48 * dpi / 96f, molduraX = 20 * dpi / 96f;
            float cabe = Math.Min((area.Height - molduraY) / Alt, (area.Width - molduraX) / Larg);
            return Math.Max(0.6f, Math.Min(desejada, cabe));
        }

        Font F(string familia, float px, string reserva)
        {
            var f = Tema.Fonte(familia, px * s, reserva);
            fontes.Add(f);
            return f;
        }

        // fontes, imagens e tamanho da janela para a escala atual
        void Dispor()
        {
            var velhas = fontes.ToArray();
            fontes.Clear();
            lSub.Font = F("Bahnschrift SemiBold", 28, "Segoe UI Semibold");
            lDesc.Font = F("Segoe UI", 15, "Microsoft Sans Serif");
            lRotuloPasta.Font = F("Bahnschrift SemiBold", 14.5f, "Segoe UI Semibold");
            lPasta.Font = F("Segoe UI", 14.5f, "Microsoft Sans Serif");
            lStatus.Font = F("Segoe UI", 14.5f, "Microsoft Sans Serif");
            lPasso.Font = F("Segoe UI", 13.5f, "Microsoft Sans Serif");
            lNome.Font = F("Bahnschrift SemiBold", 16, "Segoe UI Semibold");
            lTelegram.Font = F("Segoe UI", 13.5f, "Microsoft Sans Serif");
            lArte.Font = F("Segoe UI", 13, "Microsoft Sans Serif");
            lRodape.Font = F("Segoe UI", 13, "Microsoft Sans Serif");
            lTitTrad.Font = lTitStatus.Font = F("Bahnschrift SemiBold", 16, "Segoe UI Semibold");
            var fItem = F("Segoe UI", 14, "Microsoft Sans Serif");
            foreach (var r in itensTrad) r.Font = fItem;
            foreach (var r in itensStatus) r.Font = fItem;
            foreach (var f in velhas) f.Dispose();
            foreach (var b in new[] { bProcurar, bInstalar, bDesinstalar }) b.Escalar(s);
            logo.Escalar(s);
            avatar.Escalar(s);
            ClientSize = new Size(X(Larg), X(Alt));
            if (capaCache != null) capaCache.Dispose();
            capaCache = MontarCapa();
            Posicionar();
        }

        // a capa do jogo no topo, sumindo no fundo
        Bitmap MontarCapa()
        {
            int w = X(Larg), h = X(AltCapa);
            var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Tema.Fundo);
                if (!Tema.AltoContraste)
                {
                    int hc = (int)Math.Round(w * (double)capa.Height / capa.Width);
                    g.DrawImage(capa, new Rectangle(0, 0, w, hc));
                    // a esquerda da capa é preta: leva para a cor do fundo, atrás do logo e do texto
                    var esq = new Rectangle(0, 0, X(470), h);
                    using (var b = new LinearGradientBrush(new Rectangle(-1, 0, esq.Width + 2, h), Tema.Fundo, Color.FromArgb(0, Tema.Fundo), 0f))
                    {
                        b.Blend = new Blend { Factors = new[] { 0f, 0.1f, 1f }, Positions = new[] { 0f, 0.55f, 1f } };
                        g.FillRectangle(b, esq);
                    }
                    var faixa = new Rectangle(0, X(190), w, h - X(190) + 1);
                    using (var b = new LinearGradientBrush(new Rectangle(0, faixa.Y - 1, w, faixa.Height + 2), Color.FromArgb(0, Tema.Fundo), Tema.Fundo, 90f))
                    {
                        b.Blend = new Blend { Factors = new[] { 0f, 0.3f, 0.85f, 1f }, Positions = new[] { 0f, 0.4f, 0.8f, 1f } };
                        g.FillRectangle(b, faixa);
                    }
                }
            }
            return bmp;
        }

        RectangleF Painel()
        {
            return new RectangleF(480 * s, 278 * s, 440 * s, (110 + 18) * s + altStatus);
        }

        void Posicionar()
        {
            logo.Bounds = R(40, 72, 330, 330 * 120f / 459);
            lSub.Bounds = R(38, 184, 410, 36);
            lDesc.Bounds = new Rectangle(X(38), X(226), X(400), lDesc.Medir(X(400)));
            lRotuloPasta.Bounds = R(500, 292, 290, 22);
            lPasta.Bounds = R(500, 316, 296, 34);
            lPasta.Text = Motor.JogoValido(pasta) ? Encurtar(pasta, lPasta.Font, lPasta.Width - X(10)) : "Nenhuma pasta escolhida";
            lPasta.AccessibleName = Motor.JogoValido(pasta) ? "Pasta do jogo: " + pasta : "Nenhuma pasta escolhida";
            bProcurar.Bounds = R(796, 308, 116, 48);
            int largStatus = X(380);
            altStatus = Math.Max(X(20), Math.Min(lStatus.Medir(largStatus), X(84)));
            lStatus.Bounds = new Rectangle(X(522), X(384), largStatus, altStatus);
            barra.Bounds = R(480, 498, 440, 6);
            PosicionarPasso();
            bInstalar.Bounds = R(476, 560, 290, 62);
            bDesinstalar.Bounds = R(762, 560, 162, 62);
            // à esquerda, embaixo da descrição: o que muda e os níveis do menu
            int y = Lista(lTitTrad, itensTrad, 38, 410, lDesc.Bottom + X(26));
            y = Lista(lTitStatus, itensStatus, 38, 410, y + X(20));
            linhaDivisoria = Math.Max(y, bInstalar.Bottom) + X(24);
            // créditos à esquerda, aviso à direita
            int yc = (int)linhaDivisoria + X(24);
            avatar.Bounds = new Rectangle(X(40), yc, X(52), X(52));
            lNome.Bounds = new Rectangle(X(104), yc - X(2), X(340), X(24));
            lTelegram.Bounds = new Rectangle(X(104), yc + X(22), X(340), X(20));
            lArte.Bounds = new Rectangle(X(104), yc + X(43), X(340), X(20));
            lRodape.Bounds = new Rectangle(X(480), yc, X(440), lRodape.Medir(X(440)));
            int fim = Math.Max(lArte.Bottom, lRodape.Bottom) + X(24);
            Alt = fim / s;
            if (ClientSize.Height != fim) ClientSize = new Size(X(Larg), fim);
            avatar.Anel = Tema.AltoContraste ? Tema.Texto : Tema.Destaque;
            Invalidate(true);
        }

        // embaixo da barra; sem a barra, encostado no botão e com a altura que o texto pedir
        void PosicionarPasso()
        {
            int fim = X(553);
            int h = Math.Max(X(20), Math.Min(lPasso.Medir(X(440)), X(62)));
            lPasso.Bounds = ocultos.Contains(barra) ? new Rectangle(X(480), fim - h, X(440), h) : R(480, 511, 440, 42);
        }

        // título e itens com marcador (o marcador é pintado no fundo); devolve onde a lista termina
        int Lista(Rotulo titulo, List<Rotulo> itens, float x, float larg, int y)
        {
            titulo.Bounds = new Rectangle(X(x), y, X(larg), X(24));
            y = titulo.Bottom + X(8);
            foreach (var r in itens)
            {
                int w = X(x + larg) - X(x + 18);
                r.Bounds = new Rectangle(X(x + 18), y, w, r.Medir(w));
                y = r.Bottom + X(5);
            }
            return y;
        }

        // corta o meio do caminho e mantém o começo e a pasta final: "D:\Steam…\RIDE 4"
        static string Encurtar(string caminho, Font f, int largura)
        {
            var fl = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (TextRenderer.MeasureText(caminho, f, Size.Empty, fl).Width <= largura) return caminho;
            int fim = caminho.LastIndexOf('\\');
            string cauda = fim > 0 ? caminho.Substring(fim) : "";
            for (int n = caminho.Length - cauda.Length - 1; n > 3; n--)
            {
                string c = caminho.Substring(0, n) + "…" + cauda;
                if (TextRenderer.MeasureText(c, f, Size.Empty, fl).Width <= largura) return c;
            }
            return "…" + cauda;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_DPICHANGED = 0x02E0;
            if (m.Msg == WM_DPICHANGED && escalaForcada <= 0)
            {
                uint dpi = (uint)((long)m.WParam & 0xFFFF);
                var r = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                var sugerido = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                s = Escala(dpi, Screen.FromRectangle(sugerido).WorkingArea);
                Dispor();
                Location = sugerido.Location;
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        void PreferenciaMudou(object o, UserPreferenceChangedEventArgs e)
        {
            if (!IsHandleCreated) return;
            BeginInvoke((MethodInvoker)delegate
            {
                bool antes = Tema.AltoContraste;
                Tema.Carregar(false);
                if (antes != Tema.AltoContraste)
                {
                    BackColor = Tema.Fundo;
                    Recolorir();
                    if (capaCache != null) capaCache.Dispose();
                    capaCache = MontarCapa();
                    Atualizar();
                }
            });
        }

        void Recolorir()
        {
            lSub.ForeColor = lNome.ForeColor = lTitTrad.ForeColor = lTitStatus.ForeColor = Tema.Texto;
            lDesc.ForeColor = lRotuloPasta.ForeColor = lTelegram.ForeColor = lPasso.ForeColor = Tema.Suave;
            foreach (var r in itensTrad) r.ForeColor = Tema.Suave;
            foreach (var r in itensStatus) r.ForeColor = Tema.Suave;
            lArte.ForeColor = lRodape.ForeColor = Tema.Discreto;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (ocupado && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Passo("Espere terminar antes de fechar.", Tema.Aviso);
                lPasso.Anunciar();
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.UserPreferenceChanged -= PreferenciaMudou;
            base.OnFormClosed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int sim = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref sim, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref sim, 4);
            }
            catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            bInstalar.Focus();
        }

        void Mostrar(Control c, bool visivel)
        {
            c.Visible = visivel;
            if (visivel) ocultos.Remove(c); else ocultos.Add(c);
        }

        void Principal(string texto, Action acao)
        {
            bInstalar.Text = texto;
            principal = acao;
        }

        void Status(Color ponto, string texto, bool urgente)
        {
            corPonto = ponto;
            lStatus.ForeColor = ponto == Tema.Erro && !Tema.AltoContraste ? Tema.Erro : Tema.Texto;
            lStatus.Vivo(urgente);
            bool igual = lStatus.Text == texto;
            lStatus.Text = texto;
            Posicionar();
            if (igual) lStatus.Anunciar();
            else lStatus.Anunciar();
        }

        void Passo(string texto, Color cor)
        {
            lPasso.ForeColor = cor;
            lPasso.Text = texto;
            PosicionarPasso();
            Mostrar(lPasso, texto.Length > 0);
        }

        public void Atualizar()
        {
            tirarMesmoAssim = false;
            bDesinstalar.Text = "&DESINSTALAR";
            analise = Motor.Analisar(pasta, pac);
            bool valido = Motor.JogoValido(pasta);
            lPasta.ForeColor = valido ? Tema.Texto : Tema.Suave;
            Mostrar(bProcurar, valido);
            if (!barraAtiva) Mostrar(barra, false);
            bool secundario = false;
            Action reinstalar = delegate { Executar(true); };
            switch (analise.Estado)
            {
                case Estado.NaoEncontrado:
                    Principal("&PROCURAR A PASTA DO JOGO", Procurar);
                    Status(Tema.Aviso, "A pasta de instalação do jogo não foi encontrada. Indique o caminho.", false);
                    Passo("Na Steam: botão direito no RIDE 4 > Gerenciar > Ver arquivos locais mostra a pasta.", Tema.Suave);
                    break;
                case Estado.Pronto:
                    Principal("&INSTALAR MOD", reinstalar);
                    Status(Tema.Ok, "Jogo encontrado e compatível. É só instalar.", false);
                    Conflito("");
                    break;
                case Estado.Instalado:
                    Principal("&REINSTALAR", reinstalar);
                    Status(Tema.Ok, "O mod já se encontra instalado. Abra o jogo pela Steam.", false);
                    Conflito(ComoLigar);
                    secundario = true;
                    break;
                case Estado.FaltaZontes:
                    Principal("&ATUALIZAR O MOD", reinstalar);
                    Status(Tema.Aviso, "A NMAX está instalada, mas ainda não aparece no jogo junto com a Zontes. Clique em Atualizar para as duas aparecerem.", false);
                    Conflito("");
                    secundario = true;
                    break;
                case Estado.OutraVersaoDoMod:
                    Principal("&ATUALIZAR O MOD", reinstalar);
                    Status(Tema.Aviso, "Há outra versão deste mod instalada. Clique em Atualizar para trocar por esta.", false);
                    Passo("", Tema.Suave);
                    secundario = true;
                    break;
                case Estado.ArquivoDeOutro:
                    Principal("&VERIFICAR DE NOVO", Reverificar);
                    Status(Tema.Erro, "Já existe um arquivo com o nome deste mod, mas ele não é deste mod. O instalador não vai mexer nele.", true);
                    Passo("Se não precisar dele, apague ou mude o nome: Paks\\" + pac.Pak, Tema.Suave);
                    break;
                case Estado.JogoMudou:
                    Principal("&VERIFICAR DE NOVO", Reverificar);
                    Status(Tema.Erro, "O jogo mudou depois que o mod foi instalado. Venda a NMAX se o jogo abrir, desinstale o mod e procure uma versão nova dele.", true);
                    Passo("Arquivo diferente: " + analise.Detalhe, Tema.Suave);
                    secundario = true;
                    break;
                case Estado.VersaoDiferente:
                    Principal("&VERIFICAR DE NOVO", Reverificar);
                    Status(Tema.Erro, "Esta versão do RIDE 4 é diferente da que o mod conhece. Verifique a integridade dos arquivos na Steam e clique em Verificar de novo.", true);
                    Passo(CaminhoSteam + " (arquivo: " + analise.Detalhe + ")", Tema.Suave);
                    break;
            }
            Mostrar(bDesinstalar, secundario);
            bInstalar.Enabled = bDesinstalar.Enabled = bProcurar.Enabled = !ocupado;
        }

        // dois mods que trocam a mesma lista do jogo nao funcionam juntos: avisa, mas deixa a pessoa decidir
        void Conflito(string texto)
        {
            var z = AvisoZontes();
            if (analise.OutroMod == null) Passo(z ?? texto, z == null ? Tema.Suave : Tema.Aviso);
            else Passo("Outro mod mexe nos mesmos arquivos do jogo: " + analise.OutroMod + ". Os dois juntos podem não funcionar.", Tema.Aviso);
        }

        string AvisoZontes()
        {
            bool tem = analise.Estado == Estado.Instalado;
            if (analise.Zontes == Zontes.OutraVersao) return "A Zontes é de outra versão. Antes de jogar, abra o instalador dela e, se ele pedir, clique em Atualizar.";
            if (analise.Zontes == Zontes.ComNmax && !tem) return "A lista da Zontes ainda conta com a NMAX. Instale a NMAX ou, antes de jogar, abra o instalador da Zontes e clique em Atualizar.";
            return null;
        }

        void Reverificar()
        {
            barraAtiva = false;
            barra.Valor = 0;
            Atualizar();
        }

        void Procurar()
        {
            var escolhida = SeletorDePasta.Escolher(this, "Escolha a pasta do RIDE 4 (a que tem o ride4.exe)",
                Motor.JogoValido(pasta) ? pasta : null);
            if (escolhida == null) return;
            var achada = Motor.Normalizar(escolhida);
            if (achada == null)
            {
                Atualizar();
                Status(Tema.Erro, "O RIDE 4 não está nessa pasta. Escolha a pasta onde o jogo está instalado.", true);
                return;
            }
            pasta = achada;
            barraAtiva = false;
            barra.Valor = 0;
            Atualizar();
            bInstalar.Focus();
        }

        void Progresso(double v, string texto)
        {
            BeginInvoke((MethodInvoker)delegate { barra.Valor = v; lPasso.Text = texto; });
        }

        void Executar(bool instalar)
        {
            if (ocupado) return;
            ocupado = true;
            barraAtiva = true;
            bInstalar.Enabled = bDesinstalar.Enabled = bProcurar.Enabled = false;
            bInstalar.Text = instalar ? "INSTALANDO…" : "REMOVENDO…";
            barra.Valor = 0;
            Mostrar(barra, true);
            Status(Tema.Suave, instalar ? "Montando a moto com os arquivos do seu jogo. Leva cerca de um minuto." : "Removendo o mod.", false);
            Passo("Preparando…", Tema.Suave);
            var t = new Thread(delegate ()
            {
                string erro = null, detalhe = null;
                bool permissao = false, garagem = false, mesmoAssim = tirarMesmoAssim;
                tirarMesmoAssim = false;
                try
                {
                    if (instalar) Motor.Instalar(pasta, pac, Progresso);
                    else Motor.Desinstalar(pasta, pac, mesmoAssim, Progresso);
                }
                catch (ErroGaragem ex) { garagem = true; erro = ex.Message; }
                catch (ErroMod ex) { erro = ex.Message; detalhe = ex.Detalhe; }
                catch (UnauthorizedAccessException) { permissao = true; }
                catch (Exception ex) { erro = "Algo deu errado: " + ex.Message; }
                BeginInvoke((MethodInvoker)delegate { Terminar(instalar, erro, detalhe, permissao, garagem); });
            });
            t.IsBackground = true;
            t.Start();
        }

        bool tirarMesmoAssim;

        void Terminar(bool instalar, string erro, string detalhe, bool permissao, bool garagem)
        {
            ocupado = false;
            if (permissao)
            {
                barraAtiva = false;
                Atualizar();
                Mostrar(barra, false);
                Status(Tema.Aviso, SemPermissao, true);
                return;
            }
            Atualizar();
            if (garagem)
            {
                bDesinstalar.Text = "TIRAR ASSI&M";
                barraAtiva = false;
                Mostrar(barra, false);
                tirarMesmoAssim = true;
                Status(Tema.Aviso, erro, true);
                Passo("Se o jogo não abre mais, clique em Tirar assim. Nada foi apagado ainda.", Tema.Suave);
                return;
            }
            if (erro != null)
            {
                barraAtiva = false;
                Mostrar(barra, false);
                Status(Tema.Erro, erro, true);
                Passo(detalhe != null ? CaminhoSteam + " (arquivo: " + detalhe + ")"
                    : analise.Estado == Estado.FaltaZontes ? "A NMAX já está no lugar. Clique em Atualizar para tentar de novo."
                    : instalar ? "A instalação não foi concluída e o jogo não foi alterado." : "A desinstalação não foi concluída.", Tema.Suave);
                return;
            }
            barra.Valor = 1;
            var z = AvisoZontes();
            if (z != null) Passo((instalar ? "Mod instalado. " : "Mod removido. ") + z, Tema.Aviso);
            else Passo(instalar ? "Mod instalado com sucesso! " + ComoLigar : analise.ArqZontes != null ? "Mod removido. A Zontes continua no jogo." : "Mod removido. O jogo voltou ao original.", Tema.Ok);
            bInstalar.Focus();
        }

        // ---------------------------------------------------------- pintura

        public void PintarFundoDe(Control c, Graphics g)
        {
            var st = g.Save();
            g.TranslateTransform(-c.Left, -c.Top);
            PintarFundo(g);
            g.Restore(st);
        }

        void PintarFundo(Graphics g)
        {
            using (var b = new SolidBrush(Tema.Fundo)) g.FillRectangle(b, ClientRectangle);
            if (capaCache != null) g.DrawImageUnscaled(capaCache, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // painel reto e fosco, com um filete ciano inclinado no canto, como o logo
            var painel = Painel();
            using (var b = new LinearGradientBrush(new RectangleF(painel.X, painel.Y - 1, painel.Width, painel.Height + 2),
                Tema.PainelCima, Tema.PainelBaixo, 90f))
                g.FillRectangle(b, painel);
            using (var p = new Pen(Tema.BordaPainel, 1.2f * s)) g.DrawRectangle(p, painel.X, painel.Y, painel.Width, painel.Height);
            if (!Tema.AltoContraste)
                using (var c = Tema.Inclinado(new RectangleF(painel.X, painel.Y - 2 * s, 64 * s, 4 * s), 2 * s))
                using (var b = new SolidBrush(Tema.Destaque)) g.FillPath(b, c);
            using (var p = new Pen(Tema.AltoContraste ? Tema.Texto : Color.FromArgb(40, Color.White), 1f * s))
                g.DrawLine(p, 500 * s, 368 * s, 900 * s, 368 * s);
            float cy = lStatus.Top + lStatus.Font.Height / 2f;
            using (var b = new SolidBrush(corPonto)) g.FillEllipse(b, 501 * s, cy - 5 * s, 10 * s, 10 * s);

            // divisória entre a parte de instalar e a de informações, e os marcadores: o triângulo ciano do logo
            using (var p = new Pen(Tema.AltoContraste ? Tema.Texto : Color.FromArgb(34, Color.White), 1f * s))
                g.DrawLine(p, 40 * s, linhaDivisoria, 920 * s, linhaDivisoria);
            using (var b = new SolidBrush(Tema.AltoContraste ? Tema.Texto : Tema.Destaque))
                foreach (var lista in new[] { itensTrad, itensStatus })
                foreach (var r in lista)
                {
                    float my = r.Top + r.Font.Height / 2f;
                    g.FillPolygon(b, new[] { new PointF(r.Left - 10 * s, my - 5 * s), new PointF(r.Left - 7 * s, my + 4 * s), new PointF(r.Left - 16 * s, my + 4 * s) });
                }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            PintarFundo(e.Graphics);
        }

        // ---------------------------------------------------------- testes (sem abrir janela)

        public void Ensaiar(bool instalar)
        {
            Executar(instalar);
            while (ocupado) { Application.DoEvents(); Thread.Sleep(10); }
            Application.DoEvents();
        }

        public void SimularProgresso(double v, string texto)
        {
            barraAtiva = true;
            Mostrar(barra, true);
            barra.Valor = v;
            Status(Tema.Suave, "Montando a moto com os arquivos do seu jogo. Leva cerca de um minuto.", false);
            Passo(texto, Tema.Suave);
            bInstalar.Text = "INSTALANDO…";
            bInstalar.Enabled = bDesinstalar.Enabled = bProcurar.Enabled = false;
        }

        public Bitmap Retrato()
        {
            var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
            using (var g = Graphics.FromImage(bmp))
            {
                PintarFundo(g);
                foreach (Control c in Controls)
                {
                    if (ocultos.Contains(c) || c.Width <= 0 || c.Height <= 0) continue;
                    using (var cb = new Bitmap(c.Width, c.Height))
                    {
                        c.DrawToBitmap(cb, new Rectangle(0, 0, c.Width, c.Height));
                        g.DrawImageUnscaled(cb, c.Left, c.Top);
                    }
                }
            }
            return bmp;
        }

        public string Acessibilidade()
        {
            var sb = new StringBuilder();
            sb.AppendLine("janela: " + AccessibilityObject.Name + " | " + AccessibleDescription);
            foreach (Control c in Controls)
            {
                if (ocultos.Contains(c)) continue;
                var a = c.AccessibilityObject;
                string vivo = "";
                var prop = c.GetType().GetProperty("LiveSetting");
                if (prop != null) vivo = " vivo=" + prop.GetValue(c, null);
                sb.AppendLine(a.Role + " | " + a.Name + (string.IsNullOrEmpty(a.Value) ? "" : " | valor=" + a.Value)
                    + (c.TabStop && c.CanSelect ? " | tab=" + c.TabIndex : "") + (c.Enabled ? "" : " | desligado") + vivo);
            }
            return sb.ToString();
        }

        protected override void Dispose(bool d)
        {
            if (d)
            {
                if (capaCache != null) capaCache.Dispose();
                foreach (var f in fontes) f.Dispose();
            }
            base.Dispose(d);
        }
    }

    static class Programa
    {
        [STAThread]
        static int Main(string[] args)
        {
            // recursos de acessibilidade do WinForms 4.7.2/4.8 (regiões vivas, UI Automation)
            try
            {
                AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures", false);
                AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures.2", false);
                AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures.3", false);
            }
            catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool hc = Array.IndexOf(args, "/hc") >= 0;
            if (hc) args = Array.FindAll(args, a => a != "/hc");
            Tema.Carregar(hc);
            Pacote pac;
            try { pac = Pacote.Ler(); }
            catch (Exception ex)
            {
                MessageBox.Show("O instalador está corrompido. Baixe de novo.\n\n" + ex.Message, "RIDE 4 Yamaha NMAX 160 ABS");
                return 1;
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            // testes internos, sem abrir janela na tela:
            //   /teste <analisar|instalar|desinstalar> <pasta> <log>
            //   /retrato <png> <pasta|-> [escala] [progresso texto]
            //   /ensaio <png> <pasta> <instalar|desinstalar> [escala]
            //   /a11y <txt> <pasta|->
            //   /dialogo <txt> <pasta>
            //   (qualquer um aceita /hc para simular o Alto Contraste)
            // nos testes, NMAX_TESTE_SAVES troca a pasta dos saves e deixa rodar com o jogo aberto
            var ts = Environment.GetEnvironmentVariable("NMAX_TESTE_SAVES");
            if (args.Length > 0 && !string.IsNullOrEmpty(ts)) { Motor.PastaSaves = ts; Motor.IgnorarJogoAberto = true; }
            if (args.Length == 4 && args[0] == "/teste")
            {
                string log = "";
                int codigo = 0;
                try
                {
                    if (args[1] == "instalar") Motor.Instalar(args[2], pac, delegate (double v, string t) { });
                    else if (args[1] == "desinstalar" || args[1] == "tirar") Motor.Desinstalar(args[2], pac, args[1] == "tirar", delegate (double v, string t) { });
                    var a = Motor.Analisar(args[2], pac);
                    log = a.Estado + (a.Detalhe != null ? " " + a.Detalhe : "") + (a.OutroMod != null ? " conflito=" + a.OutroMod : "") + (a.Zontes != Zontes.Nao ? " zontes=" + a.Zontes : "");
                }
                catch (Exception ex) { log = "ERRO " + ex.GetType().Name + ": " + ex.Message; codigo = 1; }
                File.WriteAllText(args[3], log, Encoding.UTF8);
                return codigo;
            }
            if (args.Length >= 3 && args[0] == "/retrato")
            {
                float esc = args.Length >= 4 ? float.Parse(args[3], inv) : 1;
                using (var j = new Janela(pac, args[2] == "-" ? "" : args[2], esc))
                {
                    j.CreateControl();
                    j.Handle.ToString();
                    if (args.Length >= 6) j.SimularProgresso(double.Parse(args[4], inv), args[5]);
                    using (var bmp = j.Retrato()) bmp.Save(args[1]);
                }
                return 0;
            }
            if (args.Length >= 4 && args[0] == "/ensaio")
            {
                float esc = args.Length >= 5 ? float.Parse(args[4], inv) : 1;
                using (var j = new Janela(pac, args[2], esc))
                {
                    j.CreateControl();
                    j.Handle.ToString();
                    j.Ensaiar(args[3] == "instalar");
                    using (var bmp = j.Retrato()) bmp.Save(args[1]);
                }
                return 0;
            }
            if (args.Length == 3 && args[0] == "/a11y")
            {
                using (var j = new Janela(pac, args[2] == "-" ? "" : args[2], 1))
                {
                    j.CreateControl();
                    j.Handle.ToString();
                    File.WriteAllText(args[1], j.Acessibilidade(), Encoding.UTF8);
                }
                return 0;
            }
            if (args.Length == 3 && args[0] == "/dialogo")
            {
                string r;
                try { r = SeletorDePasta.Ensaiar(args[2]); }
                catch (Exception ex) { r = "ERRO " + ex.Message; }
                File.WriteAllText(args[1], r, Encoding.UTF8);
                return 0;
            }

            Application.Run(new Janela(pac, null, 0));
            return 0;
        }
    }
}
