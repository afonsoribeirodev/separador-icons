using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualBasic.FileIO;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Separador de Ícones")]
[assembly: AssemblyProduct("Separador de Ícones")]
[assembly: AssemblyVersion("1.2.0.0")]

namespace Separador
{
    class App : Application
    {
        const string Id = "SeparadorIcons", Titulo = "Separador de Ícones";
        public readonly List<JanelaCaixa> Janelas = new List<JanelaCaixa>();
        readonly Dictionary<string, KeyValuePair<DateTime, ImageSource>> icones = new Dictionary<string, KeyValuePair<DateTime, ImageSource>>();
        readonly List<FileSystemWatcher> vigias = new List<FileSystemWatcher>();
        JanelaMusica musica;
        Config config;
        WF.NotifyIcon bandeja;
        JanelaDefinicoes definicoes;
        DispatcherTimer espera;
        HwndSource ouvinte;
        bool nativos;

        [STAThread]
        static void Main(string[] args)
        {
            EventWaitHandle sair = new EventWaitHandle(false, EventResetMode.AutoReset, Id + "Sair");
            EventWaitHandle abrir = new EventWaitHandle(false, EventResetMode.AutoReset, Id + "Abrir");
            using (Mutex m = new Mutex(false, Id + "Unico"))
            {
                bool meu;
                try { meu = m.WaitOne(args.Contains("--reinicio") ? 10000 : 0); } catch (AbandonedMutexException) { meu = true; }
                if (args.Contains("--sair"))
                {
                    // Sem nenhuma cópia aberta, serve para recuperar os ícones depois de um fecho forçado.
                    if (meu) { Nativo.MostrarIconesWindows(true); m.ReleaseMutex(); } else sair.Set();
                    return;
                }
                // Já está aberta: clicar no ícone mostra as definições.
                if (!meu) { Nativo.AllowSetForegroundWindow(-1); abrir.Set(); return; }
                try
                {
                    App a = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    ThreadPool.RegisterWaitForSingleObject(sair, delegate { a.Dispatcher.BeginInvoke(new Action(a.Shutdown)); }, null, -1, true);
                    ThreadPool.RegisterWaitForSingleObject(abrir, delegate { a.Dispatcher.BeginInvoke(new Action(a.Definicoes)); }, null, -1, false);
                    a.Run();
                }
                finally { Nativo.MostrarIconesWindows(true); m.ReleaseMutex(); }
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            config = Config.Ler();
            bool primeira = config.Caixas.Count == 0;
            if (primeira) Organizar();
            foreach (Caixa c in config.Caixas) Criar(c);
            Atualizar();
            if (config.MusicaX == Double.MinValue) LugarDaMusica();
            musica = new JanelaMusica(this) { Left = config.MusicaX, Top = config.MusicaY,
                Width = config.MusicaLargura, Height = config.MusicaAltura };
            if (config.MusicaVisivel) musica.Show();
            if (config.IniciarComWindows) AplicarArranque();
            Bandeja();
            Nativo.MostrarIconesWindows(false);
            // No arranque do PC o ambiente de trabalho pode ainda estar a carregar e voltar a mostrar os ícones.
            DispatcherTimer outra = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            outra.Tick += delegate { outra.Stop(); Nativo.MostrarIconesWindows(nativos); };
            outra.Start();
            // Só depois de arrancar: um erro no arranque deve fechar a app, não deixá-la a meio.
            DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs x) { x.Handled = true; Erro(x.Exception); };

            espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            espera.Tick += delegate { espera.Stop(); Atualizar(); };
            foreach (string p in new[] { Ambiente.Pessoal, Ambiente.Publico })
            {
                if (!Directory.Exists(p)) continue;
                FileSystemWatcher v = new FileSystemWatcher(p);
                v.Created += Mudou; v.Deleted += Mudou; v.Changed += Mudou;
                v.Renamed += delegate(object s, RenamedEventArgs x) { Dispatcher.BeginInvoke(new Action(delegate { Trocar(x.OldFullPath, x.FullPath); })); };
                v.EnableRaisingEvents = true; vigias.Add(v);
            }

            // Se o Explorador reiniciar, as caixas perdem a janela a que estavam presas: recomeçar.
            int barraCriada = Nativo.RegisterWindowMessage("TaskbarCreated");
            ouvinte = new HwndSource(new HwndSourceParameters(Id) { Width = 0, Height = 0, WindowStyle = 0 });
            ouvinte.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool t)
            {
                if (msg == barraCriada) { Process.Start(Assembly.GetExecutingAssembly().Location, "--reinicio"); Shutdown(); }
                return IntPtr.Zero;
            });
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += EcraMudou;
            if (primeira) Definicoes();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= EcraMudou;
            if (bandeja != null) bandeja.Dispose();
            base.OnExit(e);
        }

        void EcraMudou(object s, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate { foreach (Window j in Todas) JanelaCaixa.DentroDoEcra(j); }));
        }

        void Mudou(object s, FileSystemEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate { espera.Stop(); espera.Start(); }));
        }

        static void Erro(Exception x) { MessageBox.Show(x.Message, Titulo, MessageBoxButton.OK, MessageBoxImage.Warning); }

        public static void Opcao(ItemCollection c, string texto, Action acao)
        {
            MenuItem i = new MenuItem { Header = texto.Replace("_", "__") };
            i.Click += delegate { acao(); };
            c.Add(i);
        }

        // ---- Caixas ----

        /// <summary>Cria as categorias iniciais e coloca-as em grelha.</summary>
        void Organizar()
        {
            string[,] tipos = { { "Música", "musica" }, { "Navegador", "navegador" }, { "Jogos", "jogos" },
                { "Ficheiros", "ficheiros" }, { "Programas", "programas" }, { "Pastas", "pastas" } };
            ILookup<string, string> porTipo = Ambiente.Itens().ToLookup(p => Ambiente.Categoria(p));
            config.Caixas.Clear();
            for (int i = 0; i < tipos.GetLength(0); i++)
                config.Caixas.Add(new Caixa { Nome = tipos[i, 0], Tipo = tipos[i, 1], Itens = porTipo[tipos[i, 1]].ToList() });
            Grelha();
        }

        /// <summary>Colunas iguais, e em cada fila todas as caixas com a mesma altura. Usa as colunas que forem precisas para caber no ecrã.</summary>
        public void Grelha()
        {
            HashSet<string> ha = new HashSet<string>(Ambiente.Itens(), StringComparer.OrdinalIgnoreCase);
            Rect area = SystemParameters.WorkArea;
            double larg = JanelaCaixa.LarguraPara(4);
            double livre = area.Width - 36 - (config.MusicaVisivel ? config.MusicaLargura + 12 : 0);
            int maxCols = Math.Max(1, (int)(livre / (larg + 12)));
            List<Caixa> ordem = null;
            Func<Caixa, int> linhas = null;
            int cols = 1;
            // Se nem com todas as colunas couber, encurta as caixas mais altas; o resto vê-se com a roda do rato.
            for (int limite = 5; limite >= 1; limite--)
            {
                int l = limite;
                linhas = c => Math.Min(l, Math.Max(1, (c.Itens.Count(x => ha.Contains(x)) + 3) / 4));
                ordem = config.Caixas.OrderBy(linhas).ToList();
                bool coube = false;
                for (cols = Math.Min(3, maxCols); cols <= maxCols; cols++)
                {
                    double total = 24;
                    for (int i = 0; i < ordem.Count; i += cols) total += JanelaCaixa.AlturaPara(ordem.Skip(i).Take(cols).Max(linhas)) + 12;
                    if (total <= area.Height) { coube = true; break; }
                }
                if (coube) break;
                cols = maxCols;
            }
            double y = area.Top + 24;
            for (int i = 0; i < ordem.Count; i += cols)
            {
                List<Caixa> fila = ordem.Skip(i).Take(cols).ToList();
                double alt = JanelaCaixa.AlturaPara(fila.Max(linhas));
                for (int k = 0; k < fila.Count; k++)
                {
                    fila[k].X = area.Left + 24 + k * (larg + 12); fila[k].Y = y;
                    fila[k].Largura = larg; fila[k].Altura = alt;
                }
                y += alt + 12;
            }
            foreach (JanelaCaixa j in Janelas) { j.Colocar(); JanelaCaixa.DentroDoEcra(j); }
            // O leitor fica onde a pessoa o pôs, a não ser que tape alguma caixa.
            Rect leitor = new Rect(Math.Max(-1e6, config.MusicaX), Math.Max(-1e6, config.MusicaY), config.MusicaLargura, config.MusicaAltura);
            if (config.MusicaX == Double.MinValue || config.Caixas.Any(c => leitor.IntersectsWith(new Rect(c.X, c.Y, c.Largura, c.Altura)))) LugarDaMusica();
            if (musica != null) { musica.Left = config.MusicaX; musica.Top = config.MusicaY; }
            config.Guardar();
        }

        /// <summary>À direita da grelha, se couber; senão, por baixo.</summary>
        void LugarDaMusica()
        {
            Rect area = SystemParameters.WorkArea;
            double x = config.Caixas.Max(c => c.X + c.Largura) + 12;
            bool cabe = x + config.MusicaLargura <= area.Right;
            config.MusicaX = cabe ? x : area.Left + 24;
            config.MusicaY = cabe ? config.Caixas.Min(c => c.Y) : config.Caixas.Max(c => c.Y + c.Altura) + 12;
            Guardar();
        }

        public IEnumerable<Window> Todas
        {
            get { return musica != null && config.MusicaVisivel ? Janelas.Concat(new Window[] { musica }) : Janelas; }
        }

        public void GuardarMusica()
        {
            if (musica.WindowState != WindowState.Normal) return;
            config.MusicaX = musica.Left; config.MusicaY = musica.Top;
            config.MusicaLargura = musica.Width; config.MusicaAltura = musica.Height; Guardar();
        }

        /// <summary>Com as posições bloqueadas, as janelas não se arrastam nem mudam de tamanho; os ícones continuam a mover-se.</summary>
        public bool Bloqueado { get { return config.Bloqueado; } }
        public event Action BloqueioMudou;

        public void AplicarBorda(Window w)
        {
            ((Border)w.Content).BorderBrush = config.Bordas ? JanelaCaixa.Linha : Brushes.Transparent;
            Nativo.Contorno(w, config.Bordas);
        }

        public void AlternarBordas()
        {
            config.Bordas = !config.Bordas; Guardar();
            foreach (JanelaCaixa j in Janelas) AplicarBorda(j);
            AplicarBorda(musica);
        }

        public void AlternarMusica()
        {
            config.MusicaVisivel = !config.MusicaVisivel; Guardar();
            if (config.MusicaVisivel && !nativos) musica.Show(); else musica.Hide();
        }

        void Criar(Caixa c)
        {
            JanelaCaixa j = new JanelaCaixa(this, c);
            Janelas.Add(j);
            if (!nativos) j.Show();
        }

        public void NovaCaixa()
        {
            string n = Pergunta.Texto("Nome da nova caixa", "");
            if (n == null) return;
            Rect a = SystemParameters.WorkArea;
            Caixa c = new Caixa { Nome = n, Largura = JanelaCaixa.LarguraPara(4), Altura = JanelaCaixa.AlturaPara(1) };
            c.X = a.Left + (a.Width - c.Largura) / 2; c.Y = a.Top + (a.Height - c.Altura) / 2;
            config.Caixas.Add(c); Criar(c); Guardar();
        }

        public void ApagarCaixa(JanelaCaixa j)
        {
            if (Janelas.Count == 1) { MessageBox.Show("Esta é a única caixa. Cria outra antes de a apagar.", Titulo); return; }
            Janelas.Remove(j); config.Caixas.Remove(j.Dados); j.Close();
            (config.Caixas.FirstOrDefault(c => c.Tipo == "ficheiros") ?? config.Caixas[0]).Itens.AddRange(j.Dados.Itens);
            Guardar(); Atualizar();
        }

        public void Guardar() { config.Guardar(); }

        static bool Igual(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public void Atualizar()
        {
            List<string> existem = Ambiente.Itens();
            HashSet<string> ha = new HashSet<string>(existem, StringComparer.OrdinalIgnoreCase);
            HashSet<string> postos = new HashSet<string>(config.Caixas.SelectMany(c => c.Itens), StringComparer.OrdinalIgnoreCase);
            bool novos = false;
            foreach (string p in existem.Where(x => !postos.Contains(x)))
            {
                string t = Ambiente.Categoria(p);
                (config.Caixas.FirstOrDefault(c => c.Tipo == t) ?? config.Caixas.FirstOrDefault(c => c.Tipo == "ficheiros") ?? config.Caixas[0]).Itens.Add(p);
                novos = true;
            }
            if (novos) Guardar();
            // Um atalho que desaparece mantém o lugar: os instaladores apagam-nos e voltam a criá-los.
            foreach (JanelaCaixa j in Janelas) j.Mostrar(j.Dados.Itens.Where(x => ha.Contains(x)).ToList());
        }

        public void Mover(string p, JanelaCaixa destino, int pos)
        {
            string antes = destino.ItemEm(pos);
            if (antes != null && Igual(antes, p)) return;
            foreach (Caixa c in config.Caixas) c.Itens.RemoveAll(x => Igual(x, p));
            List<string> l = destino.Dados.Itens;
            int i = antes == null ? -1 : l.FindIndex(x => Igual(x, antes));
            l.Insert(i < 0 ? l.Count : i, p);
            Guardar(); Atualizar();
        }

        void Trocar(string velho, string novo)
        {
            if (!config.Caixas.Any(c => c.Itens.Any(x => Igual(x, novo))) || Igual(velho, novo))
                foreach (Caixa c in config.Caixas)
                {
                    int i = c.Itens.FindIndex(x => Igual(x, velho));
                    if (i >= 0) { c.Itens[i] = novo; Guardar(); }
                }
            Atualizar();
        }

        // ---- Ficheiros ----

        public ImageSource Icone(string p)
        {
            // A Reciclagem muda de imagem (cheia/vazia), por isso nunca fica em cache.
            DateTime d = Ambiente.Virtual(p) ? DateTime.UtcNow : File.GetLastWriteTimeUtc(p);
            KeyValuePair<DateTime, ImageSource> k;
            if (icones.TryGetValue(p, out k) && k.Key == d) return k.Value;
            ImageSource i = Nativo.Imagem(p, 96);
            if (i != null) icones[p] = new KeyValuePair<DateTime, ImageSource>(d, i);
            return i;
        }

        public void Executar(string f, string args)
        {
            try { Process.Start(new ProcessStartInfo(f, args) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception x) { if (x.NativeErrorCode != 1223) Erro(x); }
        }

        public void Abrir(string p)
        {
            if (Ambiente.Virtual(p)) Executar("explorer.exe", p); else Executar(p, "");
        }

        public void Receber(string[] f, bool mover, JanelaCaixa destino, int pos)
        {
            foreach (string o in f)
            {
                string d = o, dir = Path.GetDirectoryName(o);
                if (dir == null) continue;
                if (!Igual(dir, Ambiente.Pessoal) && !Igual(dir, Ambiente.Publico))
                {
                    d = Path.Combine(Ambiente.Pessoal, Path.GetFileName(o));
                    try
                    {
                        if (Directory.Exists(o))
                        {
                            if (mover) FileSystem.MoveDirectory(o, d, UIOption.AllDialogs); else FileSystem.CopyDirectory(o, d, UIOption.AllDialogs);
                        }
                        else if (mover) FileSystem.MoveFile(o, d, UIOption.AllDialogs);
                        else FileSystem.CopyFile(o, d, UIOption.AllDialogs);
                    }
                    catch (OperationCanceledException) { continue; }
                    catch (Exception x) { Erro(x); continue; }
                }
                Mover(d, destino, pos);
                if (pos < int.MaxValue) pos++;
            }
        }

        public void MudarNome(string p)
        {
            string atual = Ambiente.Nome(p), n = Pergunta.Texto("Novo nome", atual);
            if (n == null || n == atual) return;
            string ext = Path.GetFileName(p).Substring(atual.Length);
            try
            {
                if (Directory.Exists(p)) FileSystem.RenameDirectory(p, n); else FileSystem.RenameFile(p, n + ext);
            }
            catch (Exception x) { Erro(x); }
        }

        public void Reciclar(string p)
        {
            try
            {
                if (Directory.Exists(p)) FileSystem.DeleteDirectory(p, UIOption.AllDialogs, RecycleOption.SendToRecycleBin);
                else FileSystem.DeleteFile(p, UIOption.AllDialogs, RecycleOption.SendToRecycleBin);
            }
            catch (OperationCanceledException) { }
            catch (Exception x) { Erro(x); }
        }

        // ---- Ícone junto ao relógio ----

        static string Arranque { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Separador de Icones.lnk"); } }

        void AplicarArranque()
        {
            try
            {
                if (!config.IniciarComWindows) { File.Delete(Arranque); return; }
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic a = sh.CreateShortcut(Arranque);
                a.TargetPath = Assembly.GetExecutingAssembly().Location; a.Save();
            }
            catch (Exception x) { Erro(x); }
        }

        public event Action OpcoesMudaram;
        public bool IniciaComWindows { get { return File.Exists(Arranque); } }
        public bool MusicaVisivel { get { return config.MusicaVisivel; } }
        public bool Bordas { get { return config.Bordas; } }
        public bool Nativos { get { return nativos; } }
        public ImageSource IconeApp
        {
            get { return System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(Desenho().Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); }
        }

        public void AlternarArranque()
        {
            config.IniciarComWindows = !IniciaComWindows;
            Guardar(); AplicarArranque();
        }

        public void AlternarBloqueio()
        {
            config.Bloqueado = !config.Bloqueado; Guardar();
            if (BloqueioMudou != null) BloqueioMudou();
        }

        public void AlternarNativos()
        {
            nativos = !nativos;
            Nativo.MostrarIconesWindows(nativos);
            foreach (Window j in Todas) if (nativos) j.Hide(); else j.Show();
        }

        public void Reorganizar()
        {
            if (MessageBox.Show("Isto volta às seis caixas iniciais e apaga a tua organização atual. Os ficheiros não são mexidos.",
                Titulo, MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
            foreach (JanelaCaixa j in Janelas) j.Close();
            Janelas.Clear(); Organizar();
            foreach (Caixa c in config.Caixas) Criar(c);
            Atualizar();
        }

        public void Definicoes()
        {
            if (definicoes == null)
            {
                definicoes = new JanelaDefinicoes(this);
                definicoes.Closed += delegate { definicoes = null; };
                definicoes.Show();
            }
            definicoes.WindowState = WindowState.Normal;
            definicoes.Activate();
        }

        void Bandeja()
        {
            WF.ContextMenuStrip m = new WF.ContextMenuStrip();
            List<Action> vistos = new List<Action>();
            Action<string, Func<bool>, Action> opcao = delegate(string nome, Func<bool> ler, Action alternar)
            {
                WF.ToolStripMenuItem i = new WF.ToolStripMenuItem(nome);
                i.Click += delegate { alternar(); if (OpcoesMudaram != null) OpcoesMudaram(); };
                vistos.Add(delegate { i.Checked = ler(); });
                m.Items.Add(i);
            };
            m.Items.Add("Definições", null, delegate { Definicoes(); });
            m.Items.Add(new WF.ToolStripSeparator());
            m.Items.Add("Nova caixa", null, delegate { NovaCaixa(); });
            m.Items.Add("Alinhar em grelha", null, delegate { Grelha(); });
            opcao("Mostrar ícones normais do Windows", () => nativos, AlternarNativos);
            opcao("Leitor de música", () => config.MusicaVisivel, AlternarMusica);
            opcao("Bordas", () => config.Bordas, AlternarBordas);
            opcao("Bloquear posições", () => config.Bloqueado, AlternarBloqueio);
            opcao("Iniciar com o Windows", () => IniciaComWindows, AlternarArranque);
            m.Items.Add("Reorganizar tudo por categorias", null, delegate { Reorganizar(); });
            m.Items.Add(new WF.ToolStripSeparator());
            m.Items.Add("Sair", null, delegate { Shutdown(); });
            m.Opening += delegate { foreach (Action a in vistos) a(); };
            bandeja = new WF.NotifyIcon { Text = Titulo, ContextMenuStrip = m, Icon = Desenho(), Visible = true };
            bandeja.MouseDoubleClick += delegate { Definicoes(); };
        }

        static System.Drawing.Icon Desenho()
        {
            return System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        }
    }
}
