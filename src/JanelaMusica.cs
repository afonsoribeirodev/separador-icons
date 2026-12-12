using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Controlo = global::Windows.Media.Control;

namespace Separador
{
    static class Espera
    {
        /// <summary>Permite usar await nas operações do Windows com o compilador antigo.</summary>
        public static TaskAwaiter<T> GetAwaiter<T>(this global::Windows.Foundation.IAsyncOperation<T> o)
        {
            TaskCompletionSource<T> t = new TaskCompletionSource<T>();
            o.Completed = delegate(global::Windows.Foundation.IAsyncOperation<T> x, global::Windows.Foundation.AsyncStatus e)
            {
                try { t.TrySetResult(x.GetResults()); } catch (Exception ex) { t.TrySetException(ex); }
            };
            return t.Task.GetAwaiter();
        }
    }

    /// <summary>Mostra e controla a música que o Windows diz estar a tocar (TIDAL, Spotify, navegador...).</summary>
    class JanelaMusica : Window
    {
        const string Tocar = "", Pausa = "", Anterior = "", Seguinte = "", Nota = "";

        readonly App app;
        readonly TextBlock titulo = Texto(14, FontWeights.SemiBold, 1), artista = Texto(12, FontWeights.Normal, 0.75);
        readonly TextBlock agora = Texto(11, FontWeights.Normal, 0.7), total = Texto(11, FontWeights.Normal, 0.7);
        readonly TextBlock semCapa = Glifo(Nota, 30);
        readonly Border capa;
        readonly Border feito = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        readonly Grid barra = new Grid { Background = Brushes.Transparent, Height = 14, Margin = new Thickness(8, 0, 8, 0), Cursor = Cursors.Hand };
        readonly Border bAnterior, bTocar, bSeguinte;
        readonly DispatcherTimer relogio = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        Controlo.GlobalSystemMediaTransportControlsSessionManager gestor;
        Controlo.GlobalSystemMediaTransportControlsSession sessao;
        TimeSpan duracao;
        string faixa;
        int tentativas;
        bool ocupado;

        static TextBlock Texto(double tamanho, FontWeight peso, double opacidade)
        {
            return new TextBlock { FontSize = tamanho, FontWeight = peso, Opacity = opacidade, Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        }

        static TextBlock Glifo(string g, double tamanho)
        {
            return new TextBlock { Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = tamanho,
                Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        static Border Botao(string g, string nome, double tamanho, Action acao)
        {
            Border b = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Brushes.Transparent,
                Child = Glifo(g, tamanho), ToolTip = nome, Margin = new Thickness(3, 0, 3, 0) };
            b.MouseEnter += delegate { b.Background = JanelaCaixa.Realce; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; acao(); };
            return b;
        }

        public JanelaMusica(App app)
        {
            this.app = app;
            Title = "Leitor de música";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            MinWidth = 270; MinHeight = 110;

            capa = new Border { Width = 106, Height = 106, CornerRadius = new CornerRadius(6), Background = JanelaCaixa.Realce, Child = semCapa };
            bAnterior = Botao(Anterior, "Anterior", 15, delegate { Mandar(0); });
            bTocar = Botao(Tocar, "Tocar ou pausar", 19, delegate { Mandar(1); });
            bSeguinte = Botao(Seguinte, "Seguinte", 15, delegate { Mandar(2); });
            StackPanel botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            botoes.Children.Add(bAnterior); botoes.Children.Add(bTocar); botoes.Children.Add(bSeguinte);

            Grid linha = new Grid { Height = 4, VerticalAlignment = VerticalAlignment.Center };
            linha.Children.Add(new Border { Background = JanelaCaixa.Alvo, CornerRadius = new CornerRadius(2) });
            linha.Children.Add(feito);
            barra.Children.Add(linha);
            barra.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Saltar(e.GetPosition(barra).X / barra.ActualWidth); };
            DockPanel tempo = new DockPanel { Margin = new Thickness(0, 5, 0, 3) };
            DockPanel.SetDock(agora, Dock.Left); DockPanel.SetDock(total, Dock.Right);
            tempo.Children.Add(agora); tempo.Children.Add(total); tempo.Children.Add(barra);

            StackPanel dados = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            dados.Children.Add(titulo); dados.Children.Add(artista); dados.Children.Add(tempo); dados.Children.Add(botoes);
            DockPanel tudo = new DockPanel { Margin = new Thickness(15) };
            DockPanel.SetDock(capa, Dock.Left);
            tudo.Children.Add(capa); tudo.Children.Add(dados);
            Border fundo = new Border { CornerRadius = new CornerRadius(8), Background = JanelaCaixa.Normal, BorderBrush = JanelaCaixa.Linha,
                BorderThickness = new Thickness(1) };
            Thumb canto = new Thumb { Width = 20, Height = 20, Cursor = Cursors.SizeNWSE, Opacity = 0,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            canto.DragDelta += delegate(object s, DragDeltaEventArgs e)
            {
                Width = Math.Max(MinWidth, Width + e.HorizontalChange); Height = Math.Max(MinHeight, Height + e.VerticalChange);
            };
            canto.DragCompleted += delegate { JanelaCaixa.EncaixarTamanho(this, app.Todas); app.GuardarMusica(); };
            Grid corpo = new Grid(); corpo.Children.Add(tudo); corpo.Children.Add(canto);
            fundo.Child = corpo;
            canto.IsEnabled = !app.Bloqueado;
            app.BloqueioMudou += delegate { canto.IsEnabled = !app.Bloqueado; };
            // Capa, texto e botões crescem juntos com a janela.
            ScaleTransform escala = new ScaleTransform();
            tudo.LayoutTransform = escala;
            tudo.VerticalAlignment = VerticalAlignment.Center;
            SizeChanged += delegate
            {
                // Janela alta: capa em cima e controlos por baixo. Janela larga: lado a lado.
                bool alta = ActualHeight > ActualWidth;
                double e = alta ? Math.Min(ActualWidth / 230, ActualHeight / 300) : Math.Min(ActualHeight / JanelaCaixa.AlturaPara(1), ActualWidth / 320);
                escala.ScaleX = escala.ScaleY = e;
                capa.Width = capa.Height = alta ? Math.Min((ActualWidth - 2) / e - 30, (ActualHeight - 2) / e - 150) : 106;
                DockPanel.SetDock(capa, alta ? Dock.Top : Dock.Left);
                dados.Margin = alta ? new Thickness(0, 10, 0, 0) : new Thickness(14, 0, 0, 0);
                tudo.VerticalAlignment = alta ? VerticalAlignment.Stretch : VerticalAlignment.Center;
                titulo.TextAlignment = artista.TextAlignment = alta ? TextAlignment.Center : TextAlignment.Left;
            };
            Content = fundo;
            fundo.ContextMenu = new ContextMenu();
            App.Opcao(fundo.ContextMenu.Items, "Ligar ou desligar bordas", app.AlternarBordas);
            App.Opcao(fundo.ContextMenu.Items, "Esconder leitor de música", app.AlternarMusica);
            fundo.MouseLeftButtonDown += delegate
            {
                if (app.Bloqueado) return;
                DragMove();
                JanelaCaixa.Encaixar(this, app.Todas);
                JanelaCaixa.DentroDoEcra(this);
                app.GuardarMusica();
            };
            SourceInitialized += delegate { JanelaCaixa.DentroDoEcra(this); Nativo.PrenderAoAmbiente(this); app.AplicarBorda(this); };
            relogio.Tick += delegate { Ler(); };
            IsVisibleChanged += delegate { if (IsVisible) { relogio.Start(); Ler(); } else relogio.Stop(); };
            Closed += delegate { relogio.Stop(); };
            Vazio();
        }

        void Vazio()
        {
            faixa = null; duracao = TimeSpan.Zero;
            titulo.Text = "Nada a tocar"; artista.Text = "Põe música e aparece aqui";
            agora.Text = total.Text = ""; feito.Width = 0;
            SemCapa(); Ativar(false, false, false);
            ((TextBlock)bTocar.Child).Text = Tocar;
        }

        void SemCapa() { capa.Background = JanelaCaixa.Realce; semCapa.Visibility = Visibility.Visible; }

        void Ativar(bool anterior, bool tocar, bool seguinte)
        {
            bAnterior.IsEnabled = anterior; bTocar.IsEnabled = tocar; bSeguinte.IsEnabled = seguinte;
            foreach (Border b in new[] { bAnterior, bTocar, bSeguinte }) b.Opacity = b.IsEnabled ? 1 : 0.35;
        }

        static string Minutos(TimeSpan t)
        {
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
        }

        async void Ler()
        {
            if (ocupado) return;
            ocupado = true;
            try
            {
                if (gestor == null) gestor = await Controlo.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                sessao = gestor.GetCurrentSession();
                if (sessao == null) { if (faixa != null) Vazio(); return; }
                var s = sessao;
                var m = await s.TryGetMediaPropertiesAsync();
                var estado = s.GetPlaybackInfo();
                bool toca = estado.PlaybackStatus == Controlo.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                ((TextBlock)bTocar.Child).Text = toca ? Pausa : Tocar;
                Ativar(estado.Controls.IsPreviousEnabled, estado.Controls.IsPlayPauseToggleEnabled || estado.Controls.IsPlayEnabled || estado.Controls.IsPauseEnabled,
                    estado.Controls.IsNextEnabled);

                var linha = s.GetTimelineProperties();
                duracao = linha.EndTime - linha.StartTime;
                TimeSpan pos = linha.Position - linha.StartTime;
                // As apps só avisam a posição de vez em quando; o resto conta-se pelo relógio.
                if (toca && linha.LastUpdatedTime.Year > 2000) pos += DateTimeOffset.Now - linha.LastUpdatedTime;
                if (pos > duracao) pos = duracao;
                if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
                bool temTempo = duracao > TimeSpan.Zero;
                agora.Text = temTempo ? Minutos(pos) : ""; total.Text = temTempo ? Minutos(duracao) : "";
                feito.Width = temTempo ? barra.ActualWidth * pos.TotalSeconds / duracao.TotalSeconds : 0;

                string nova = s.SourceAppUserModelId + "|" + m.Title + "|" + m.Artist;
                if (nova != faixa)
                {
                    faixa = nova; tentativas = 0; SemCapa();
                    titulo.Text = String.IsNullOrEmpty(m.Title) ? "Sem título" : m.Title;
                    artista.Text = m.Artist; titulo.ToolTip = titulo.Text; artista.ToolTip = String.IsNullOrEmpty(m.Artist) ? null : m.Artist;
                }
                // A capa costuma chegar depois do título, e a primeira pode ainda ser a da faixa anterior.
                if (tentativas++ < 5 && m.Thumbnail != null) await LerCapa(m.Thumbnail);
            }
            catch (Exception) { gestor = null; if (faixa != null) Vazio(); }
            finally { ocupado = false; }
        }

        async Task LerCapa(global::Windows.Storage.Streams.IRandomAccessStreamReference r)
        {
            try
            {
                using (var origem = await r.OpenReadAsync())
                using (var leitor = new global::Windows.Storage.Streams.DataReader(origem))
                {
                    byte[] bytes = new byte[await leitor.LoadAsync((uint)origem.Size)];
                    leitor.ReadBytes(bytes);
                    MemoryStream mem = new MemoryStream(bytes);
                    BitmapImage b = new BitmapImage();
                    b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 640; b.StreamSource = mem; b.EndInit();
                    b.Freeze();
                    capa.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                    semCapa.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception) { }
        }

        async void Mandar(int o)
        {
            if (sessao == null) return;
            try
            {
                if (o == 0) await sessao.TrySkipPreviousAsync();
                else if (o == 1) await sessao.TryTogglePlayPauseAsync();
                else await sessao.TrySkipNextAsync();
            }
            catch (Exception) { }
            Ler();
        }

        async void Saltar(double parte)
        {
            if (sessao == null || duracao <= TimeSpan.Zero) return;
            try
            {
                long inicio = sessao.GetTimelineProperties().StartTime.Ticks;
                await sessao.TryChangePlaybackPositionAsync(inicio + (long)(duracao.Ticks * Math.Max(0, Math.Min(1, parte))));
            }
            catch (Exception) { }
        }
    }
}
