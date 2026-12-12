using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Separador
{
    /// <summary>Uma caixa: título para arrastar, ícones lá dentro e um canto para redimensionar.</summary>
    class JanelaCaixa : Window
    {
        public const double LCel = 84, ACel = 92, Topo = 36, Margem = 8;
        const double Grelha = 12;
        const string Formato = "SeparadorItem";

        public readonly Caixa Dados;
        readonly App app;
        readonly WrapPanel painel = new WrapPanel();
        readonly Border fundo;
        readonly TextBlock titulo;
        readonly TextBlock vazio;
        Point inicio;
        Border premido;

        public static readonly Brush Normal = Cor(0x01, 0, 0, 0), Alvo = Cor(0x28, 255, 255, 255);
        public static readonly Brush Linha = Cor(0x18, 255, 255, 255), Realce = Cor(0x1C, 255, 255, 255);

        static Brush Cor(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s;
        }

        public static double LarguraPara(int colunas) { return LCel * colunas + Margem * 2 + 2; }
        public static double AlturaPara(int linhas) { return ACel * linhas + Topo + Margem + 2; }

        public JanelaCaixa(App app, Caixa dados)
        {
            this.app = app; Dados = dados;
            Title = dados.Nome;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            MinWidth = LarguraPara(2); MinHeight = AlturaPara(1);
            Width = Math.Max(MinWidth, dados.Largura); Height = Math.Max(MinHeight, dados.Altura);
            Left = dados.X; Top = dados.Y;

            titulo = new TextBlock { Text = dados.Nome, Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            Border barra = new Border { Height = Topo, Background = Brushes.Transparent, Cursor = Cursors.SizeAll, Child = titulo,
                ToolTip = "Arrasta para mover. Duplo clique para mudar o nome." };
            barra.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { MudarNome(); return; }
                if (app.Bloqueado) return;
                DragMove();
                Encaixar(this, app.Todas);
                DentroDoEcra(this); GuardarPosicao();
            };
            DockPanel.SetDock(barra, Dock.Top);

            vazio = new TextBlock { Text = "Arrasta ícones para aqui", Foreground = Cor(0xB0, 255, 255, 255), FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            ScrollViewer rolo = new ScrollViewer { Content = painel, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Margin = new Thickness(Margem, 0, Margem, Margem), Background = Brushes.Transparent, Focusable = false };
            Thumb canto = new Thumb { Width = 18, Height = 18, Cursor = Cursors.SizeNWSE, Opacity = 0,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            canto.DragDelta += delegate(object s, DragDeltaEventArgs e)
            {
                Width = Math.Max(MinWidth, Width + e.HorizontalChange); Height = Math.Max(MinHeight, Height + e.VerticalChange);
            };
            canto.DragCompleted += delegate
            {
                // Encaixa num número certo de ícones.
                Width = LarguraPara(Math.Max(2, (int)Math.Round((Width - LarguraPara(0)) / LCel)));
                Height = AlturaPara(Math.Max(1, (int)Math.Round((Height - AlturaPara(0)) / ACel)));
                GuardarPosicao();
            };
            Grid corpo = new Grid();
            corpo.Children.Add(rolo); corpo.Children.Add(vazio); corpo.Children.Add(canto);
            DockPanel doca = new DockPanel(); doca.Children.Add(barra); doca.Children.Add(corpo);
            fundo = new Border { CornerRadius = new CornerRadius(8), Background = Normal, BorderBrush = Linha, BorderThickness = new Thickness(1), Child = doca };
            Content = fundo;

            ContextMenu m = new ContextMenu();
            App.Opcao(m.Items, "Mudar nome da caixa", MudarNome);
            App.Opcao(m.Items, "Nova caixa", app.NovaCaixa);
            App.Opcao(m.Items, "Ordenar por nome", Ordenar);
            App.Opcao(m.Items, "Ligar ou desligar bordas", app.AlternarBordas);
            m.Items.Add(new Separator());
            App.Opcao(m.Items, "Apagar caixa (os ícones ficam)", delegate { app.ApagarCaixa(this); });
            fundo.ContextMenu = m;
            app.BloqueioMudou += delegate { canto.IsEnabled = !app.Bloqueado; barra.Cursor = app.Bloqueado ? Cursors.Arrow : Cursors.SizeAll; };
            canto.IsEnabled = !app.Bloqueado; barra.Cursor = app.Bloqueado ? Cursors.Arrow : Cursors.SizeAll;

            AllowDrop = true;
            DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effects = Efeito(e); e.Handled = true;
                fundo.Background = e.Effects == DragDropEffects.None ? Normal : Alvo;
            };
            DragLeave += delegate { fundo.Background = Normal; };
            Drop += Largar;
            SourceInitialized += delegate { DentroDoEcra(this); Nativo.PrenderAoAmbiente(this); app.AplicarBorda(this); };
        }

        static DragDropEffects Efeito(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(Formato)) return DragDropEffects.Move;
            string[] f = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (f == null || f.Length == 0) return DragDropEffects.None;
            // Como no Explorador: mesmo disco move, disco diferente (ou Ctrl) copia.
            bool copiar = (e.KeyStates & DragDropKeyStates.ControlKey) != 0
                || !String.Equals(Path.GetPathRoot(f[0]), Path.GetPathRoot(Ambiente.Pessoal), StringComparison.OrdinalIgnoreCase);
            DragDropEffects d = copiar ? DragDropEffects.Copy : DragDropEffects.Move;
            return (e.AllowedEffects & d) != 0 ? d : e.AllowedEffects & DragDropEffects.Copy;
        }

        void Largar(object s, DragEventArgs e)
        {
            fundo.Background = Normal; e.Handled = true;
            int pos = Posicao(e.GetPosition(painel));
            string interno = e.Data.GetData(Formato) as string;
            if (interno != null) { e.Effects = DragDropEffects.Move; app.Mover(interno, this, pos); return; }
            string[] f = e.Data.GetData(DataFormats.FileDrop) as string[];
            DragDropEffects efeito = Efeito(e);
            // Quem move o ficheiro somos nós; responder "Move" faria a origem apagá-lo outra vez.
            e.Effects = DragDropEffects.None;
            if (f == null || efeito == DragDropEffects.None) return;
            Dispatcher.BeginInvoke(new Action(delegate { app.Receber(f, efeito == DragDropEffects.Move, this, pos); }));
        }

        int Posicao(Point p)
        {
            int cols = Math.Max(1, (int)(painel.ActualWidth / LCel));
            int col = Math.Max(0, Math.Min(cols, (int)Math.Round(p.X / LCel)));
            return Math.Min(painel.Children.Count, Math.Max(0, (int)(p.Y / ACel)) * cols + col);
        }

        /// <summary>Caminho do ícone nessa posição visível, ou null se for depois do último.</summary>
        public string ItemEm(int i) { return i < painel.Children.Count ? (string)((Border)painel.Children[i]).Tag : null; }

        public void Mostrar(IEnumerable<string> visiveis)
        {
            painel.Children.Clear();
            foreach (string p in visiveis) painel.Children.Add(Celula(p));
            vazio.Visibility = painel.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        Border Celula(string p)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(2, 6, 2, 0) };
            Image img = new Image { Source = app.Icone(p), Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock { Text = Ambiente.Nome(p), Foreground = Brushes.White, FontSize = 12, LineHeight = 15,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight, MaxHeight = 30, Margin = new Thickness(0, 4, 0, 0),
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis });
            Border b = new Border { Width = LCel, Height = ACel, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent,
                Child = sp, Tag = p, ToolTip = Ambiente.Nome(p) };
            b.MouseEnter += delegate { b.Background = Realce; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (e.ClickCount == 2) { premido = null; app.Abrir(p); return; }
                premido = b; inicio = e.GetPosition(this);
            };
            b.MouseLeftButtonUp += delegate { premido = null; };
            b.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (premido != b || e.LeftButton != MouseButtonState.Pressed) return;
                Vector d = e.GetPosition(this) - inicio;
                if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                premido = null;
                DataObject o = new DataObject(Formato, p);
                if (!Ambiente.Virtual(p)) o.SetData(DataFormats.FileDrop, new[] { p });
                b.Opacity = 0.4;
                try { DragDrop.DoDragDrop(b, o, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); }
                finally { b.Opacity = 1; }
            };
            // Construído ao abrir, para a lista de caixas estar sempre atual.
            b.ContextMenu = new ContextMenu();
            b.ContextMenu.Opened += delegate { EncherMenu(b.ContextMenu, p); };
            App.Opcao(b.ContextMenu.Items, "Abrir", delegate { });
            return b;
        }

        void EncherMenu(ContextMenu m, string p)
        {
            m.Items.Clear();
            App.Opcao(m.Items, "Abrir", delegate { app.Abrir(p); });
            MenuItem mover = new MenuItem { Header = "Mover para" };
            foreach (JanelaCaixa j in app.Janelas.Where(x => x != this))
            {
                JanelaCaixa destino = j;
                App.Opcao(mover.Items, j.Dados.Nome, delegate { app.Mover(p, destino, int.MaxValue); });
            }
            mover.IsEnabled = mover.Items.Count > 0;
            m.Items.Add(mover);
            if (Ambiente.Virtual(p)) return;
            App.Opcao(m.Items, "Mostrar no Explorador", delegate { app.Executar("explorer.exe", "/select,\"" + p + "\""); });
            m.Items.Add(new Separator());
            App.Opcao(m.Items, "Mudar nome", delegate { app.MudarNome(p); });
            App.Opcao(m.Items, "Enviar para a Reciclagem", delegate { app.Reciclar(p); });
        }

        void MudarNome()
        {
            string n = Pergunta.Texto("Nome da caixa", Dados.Nome);
            if (n == null) return;
            Dados.Nome = titulo.Text = Title = n; app.Guardar();
        }

        void Ordenar()
        {
            Dados.Itens = Dados.Itens.OrderBy(x => Ambiente.Nome(x), StringComparer.CurrentCultureIgnoreCase).ToList();
            app.Guardar(); app.Atualizar();
        }

        /// <summary>Alinha com as caixas vizinhas, se estiverem perto; senão, com a grelha.</summary>
        public static void Encaixar(Window w, IEnumerable<Window> todas)
        {
            List<Window> o = todas.Where(j => j != w).ToList();
            w.Left = Perto(w.Left, o.SelectMany(j => new[] { j.Left, j.Left + j.Width + Grelha, j.Left - w.Width - Grelha }));
            w.Top = Perto(w.Top, o.SelectMany(j => new[] { j.Top, j.Top + j.Height + Grelha, j.Top - w.Height - Grelha }));
        }

        /// <summary>Ao redimensionar, alinha a margem direita e a de baixo com as das outras janelas.</summary>
        public static void EncaixarTamanho(Window w, IEnumerable<Window> todas)
        {
            List<Window> o = todas.Where(j => j != w).ToList();
            w.Width = Math.Max(w.MinWidth, Perto(w.Left + w.Width, o.SelectMany(j => new[] { j.Left + j.Width, j.Left - Grelha })) - w.Left);
            w.Height = Math.Max(w.MinHeight, Perto(w.Top + w.Height, o.SelectMany(j => new[] { j.Top + j.Height, j.Top - Grelha })) - w.Top);
        }

        static double Perto(double v, IEnumerable<double> linhas)
        {
            List<double> p = linhas.Where(x => Math.Abs(x - v) <= 30).OrderBy(x => Math.Abs(x - v)).ToList();
            return p.Count > 0 ? p[0] : Math.Round(v / Grelha) * Grelha;
        }

        public void Colocar() { Left = Dados.X; Top = Dados.Y; Width = Dados.Largura; Height = Dados.Altura; }

        public static void DentroDoEcra(Window w)
        {
            double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop;
            w.Left = Math.Max(l, Math.Min(w.Left, l + SystemParameters.VirtualScreenWidth - w.Width));
            w.Top = Math.Max(t, Math.Min(w.Top, t + SystemParameters.VirtualScreenHeight - Topo * 2));
        }

        void GuardarPosicao()
        {
            if (WindowState != WindowState.Normal) return;
            Dados.X = Left; Dados.Y = Top; Dados.Largura = Width; Dados.Altura = Height; app.Guardar();
        }
    }

    static class Pergunta
    {
        public static string Texto(string rotulo, string valor)
        {
            Window w = new Window { Title = "Separador de Ícones", Width = 340, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, ShowInTaskbar = false, FontFamily = new FontFamily("Segoe UI"), FontSize = 13 };
            TextBox t = new TextBox { Text = valor, Padding = new Thickness(6, 5, 6, 5), Margin = new Thickness(0, 6, 0, 14) };
            Button ok = new Button { Content = "Guardar", IsDefault = true, Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 8, 0) };
            Button nao = new Button { Content = "Cancelar", IsCancel = true, Padding = new Thickness(16, 5, 16, 5) };
            ok.Click += delegate { w.DialogResult = true; };
            StackPanel b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            b.Children.Add(ok); b.Children.Add(nao);
            StackPanel p = new StackPanel { Margin = new Thickness(16) };
            p.Children.Add(new TextBlock { Text = rotulo }); p.Children.Add(t); p.Children.Add(b);
            w.Content = p;
            w.Loaded += delegate { w.Activate(); t.Focus(); t.SelectAll(); };
            return w.ShowDialog() == true && t.Text.Trim() != "" ? t.Text.Trim() : null;
        }
    }
}
