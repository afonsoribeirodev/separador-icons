using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Separador
{
    public class Caixa
    {
        public string Nome { get; set; }
        public string Tipo { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Largura { get; set; }
        public double Altura { get; set; }
        public List<string> Itens { get; set; }
        public Caixa() { Itens = new List<string>(); Tipo = ""; }
    }

    public class Config
    {
        public List<Caixa> Caixas { get; set; }
        public bool IniciarComWindows { get; set; }
        public bool MusicaVisivel { get; set; }
        public bool Bordas { get; set; }
        public bool Bloqueado { get; set; }
        /// <summary>Posição do leitor de música; negativa enquanto não tiver lugar.</summary>
        public double MusicaX { get; set; }
        public double MusicaY { get; set; }
        public double MusicaLargura { get; set; }
        public double MusicaAltura { get; set; }
        public Config() { Caixas = new List<Caixa>(); MusicaVisivel = true; Bordas = true; MusicaX = MusicaY = Double.MinValue;
            MusicaLargura = JanelaCaixa.LarguraPara(4); MusicaAltura = JanelaCaixa.AlturaPara(1); }

        static string Ficheiro { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "caixas.json"); } }

        public static Config Ler()
        {
            if (!File.Exists(Ficheiro)) return new Config();
            try
            {
                Config c = new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(Ficheiro, Encoding.UTF8));
                if (c != null && c.Caixas != null) return c;
            }
            catch (Exception) { }
            // Não perder a organização da pessoa só porque o ficheiro ficou ilegível.
            File.Copy(Ficheiro, Ficheiro + ".estragado", true);
            return new Config();
        }

        public void Guardar()
        {
            string tmp = Ficheiro + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this), new UTF8Encoding(false));
            if (File.Exists(Ficheiro)) File.Replace(tmp, Ficheiro, null); else File.Move(tmp, Ficheiro);
        }
    }

    /// <summary>O que existe no ambiente de trabalho e a categoria sugerida para cada coisa.</summary>
    static class Ambiente
    {
        public static readonly string Pessoal = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public static readonly string Publico = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        const string Reciclagem = "::{645FF040-5081-101B-9F08-00AA002F954E}";
        const string EstePC = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";

        static readonly string[] Navegadores = { "brave", "chrome", "firefox", "msedge", "opera", "vivaldi" };
        static readonly string[] Musica = { "tidal", "spotify", "vlc", "deezer", "itunes", "foobar", "audacity", "musicbee" };
        static readonly string[] Jogos = { "steam", "epic games", "epicgames", "minecraft", "aflauncher", "mcreator", "riot",
            "ubisoft", "battle.net", "gog galaxy", "roblox", "curseforge", "prism", "modrinth", "eadesktop" };

        public static bool Virtual(string p) { return p.StartsWith("::"); }

        public static string Nome(string p)
        {
            if (p == Reciclagem) return "Reciclagem";
            if (p == EstePC) return "Este PC";
            string e = Path.GetExtension(p).ToLowerInvariant();
            return e == ".lnk" || e == ".url" ? Path.GetFileNameWithoutExtension(p) : Path.GetFileName(p);
        }

        static bool IconeAtivo(string clsid, bool normal)
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel",
                clsid.Substring(2), null);
            return v is int ? (int)v == 0 : normal;
        }

        public static List<string> Itens()
        {
            List<string> r = new List<string>();
            foreach (string pasta in new[] { Pessoal, Publico })
            {
                if (!Directory.Exists(pasta)) continue;
                foreach (FileSystemInfo f in new DirectoryInfo(pasta).GetFileSystemInfos().OrderBy(x => x.Name))
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0) r.Add(f.FullName);
            }
            if (IconeAtivo(EstePC, false)) r.Add(EstePC);
            if (IconeAtivo(Reciclagem, true)) r.Add(Reciclagem);
            return r;
        }

        public static string Categoria(string p)
        {
            if (Virtual(p)) return "ficheiros";
            if (Directory.Exists(p)) return "pastas";
            string ext = Path.GetExtension(p).ToLowerInvariant(), alvo = "";
            if (ext == ".lnk")
            {
                try
                {
                    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    alvo = (string)shell.CreateShortcut(p).TargetPath ?? "";
                }
                catch (Exception) { }
                if (Directory.Exists(alvo)) return "pastas";
                alvo = alvo.Substring(alvo.LastIndexOf('\\') + 1);
            }
            else if (ext == ".url")
            {
                try { alvo = File.ReadAllText(p); } catch (IOException) { }
                if (alvo.IndexOf("URL=http", StringComparison.OrdinalIgnoreCase) >= 0) return "navegador";
            }
            else if (ext != ".exe") return "ficheiros";

            // Só o nome e o executável: o resto do caminho daria falsos positivos.
            string t = (Path.GetFileNameWithoutExtension(p) + " " + alvo).ToLowerInvariant();
            if (Musica.Any(x => t.Contains(x))) return "musica";
            if (Jogos.Any(x => t.Contains(x))) return "jogos";
            if (Navegadores.Any(x => t.Contains(x))) return "navegador";
            return "programas";
        }
    }
}
