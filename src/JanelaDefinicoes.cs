using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace Separador
{
    /// <summary>A janela que abre quando se clica no ícone da aplicação.</summary>
    class JanelaDefinicoes : Window
    {
        const string Estilos = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Interruptor' TargetType='ToggleButton'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToggleButton'>
      <Border x:Name='f' Width='40' Height='20' CornerRadius='10' Background='#00FFFFFF' BorderBrush='#99FFFFFF' BorderThickness='1'>
        <Ellipse x:Name='b' Width='12' Height='12' Fill='#CCFFFFFF' HorizontalAlignment='Left' Margin='3,0'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='f' Property='Background' Value='#4CC2FF'/><Setter TargetName='f' Property='BorderBrush' Value='#4CC2FF'/>
          <Setter TargetName='b' Property='Fill' Value='#101318'/><Setter TargetName='b' Property='HorizontalAlignment' Value='Right'/>
        </Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='BorderBrush' Value='White'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Botao' TargetType='Button'>
    <Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='White'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='f' CornerRadius='5' Background='#14FFFFFF' BorderBrush='#1FFFFFFF' BorderThickness='1' Padding='14,8'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='f' Property='Background' Value='#26FFFFFF'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='BorderBrush' Value='#99FFFFFF'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

        readonly List<Action> atualizar = new List<Action>();

        public JanelaDefinicoes(App app)
        {
            Title = "Separador de Ícones";
            Icon = app.IconeApp;
            Width = 420; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1E, 0x24)); Foreground = Brushes.White;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 14;
            Resources = (ResourceDictionary)XamlReader.Parse(Estilos);

            StackPanel p = new StackPanel { Margin = new Thickness(24, 14, 24, 24) };
            Linha(p, "Iniciar com o Windows", () => app.IniciaComWindows, app.AlternarArranque);
            Linha(p, "Leitor de música", () => app.MusicaVisivel, app.AlternarMusica);
            Linha(p, "Bordas", () => app.Bordas, app.AlternarBordas);
            Linha(p, "Bloquear posições", () => app.Bloqueado, app.AlternarBloqueio);
            Linha(p, "Mostrar ícones normais do Windows", () => app.Nativos, app.AlternarNativos);

            UniformGrid g = new UniformGrid { Columns = 2, Margin = new Thickness(-4, 14, -4, 0) };
            Botao(g, "Nova caixa", app.NovaCaixa);
            Botao(g, "Alinhar em grelha", app.Grelha);
            Botao(g, "Repor categorias", app.Reorganizar);
            Botao(g, "Sair da aplicação", app.Shutdown);
            p.Children.Add(g);
            Content = p;
            SourceInitialized += delegate { Nativo.TituloEscuro(this); };
            app.OpcoesMudaram += Refrescar;
            Closed += delegate { app.OpcoesMudaram -= Refrescar; };
        }

        void Refrescar() { foreach (Action a in atualizar) a(); }

        void Linha(Panel p, string nome, Func<bool> ler, Action alternar)
        {
            ToggleButton t = new ToggleButton { Style = (Style)Resources["Interruptor"], IsChecked = ler(), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(t, nome);
            t.Click += delegate { alternar(); t.IsChecked = ler(); };
            atualizar.Add(delegate { t.IsChecked = ler(); });
            DockPanel d = new DockPanel { Height = 42 };
            DockPanel.SetDock(t, Dock.Right);
            d.Children.Add(t);
            d.Children.Add(new TextBlock { Text = nome, VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(d);
        }

        void Botao(Panel p, string nome, Action acao)
        {
            Button b = new Button { Content = nome, Style = (Style)Resources["Botao"], Margin = new Thickness(4) };
            b.Click += delegate { acao(); };
            p.Children.Add(b);
        }
    }
}
