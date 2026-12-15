using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Separador
{
    /// <summary>Chamadas ao Windows: ícones nativos, ordem das janelas e imagens dos ficheiros.</summary>
    static class Nativo
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string m);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbm); }

        [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int estado, flags; public uint cor; public int anim; }
        [StructLayout(LayoutKind.Sequential)] struct ATRIBUTO { public int id; public IntPtr dados; public IntPtr tamanho; }
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref ATRIBUTO a);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int t);

        /// <summary>Vidro fosco do Windows por trás da janela, com cantos redondos.</summary>
        static void Blur(IntPtr h)
        {
            int redondo = 2;
            DwmSetWindowAttribute(h, 33, ref redondo, 4);
            ACCENT a = new ACCENT { estado = 4, flags = 0, cor = 0x01000000 };
            int t = Marshal.SizeOf(a);
            IntPtr p = Marshal.AllocHGlobal(t);
            try
            {
                Marshal.StructureToPtr(a, p, false);
                ATRIBUTO d = new ATRIBUTO { id = 19, dados = p, tamanho = new IntPtr(t) };
                SetWindowCompositionAttribute(h, ref d);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>O Windows desenha um contorno próprio nas janelas de cantos redondos.</summary>
        public static void Contorno(Window w, bool ligado)
        {
            int cor = ligado ? -1 : -2;
            DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 34, ref cor, 4);
        }

        public static void TituloEscuro(Window w)
        {
            int sim = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref sim, 4);
        }

        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);

        static readonly IntPtr Fundo = new IntPtr(1);

        static IntPtr VistaAmbiente()
        {
            IntPtr v = FindWindowEx(FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
            if (v == IntPtr.Zero)
                EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    IntPtr f = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (f != IntPtr.Zero) v = f;
                    return f == IntPtr.Zero;
                }, IntPtr.Zero);
            return v;
        }

        /// <summary>Só mexe na visibilidade da lista; a definição do Windows e as posições ficam intactas.</summary>
        public static void MostrarIconesWindows(bool mostrar)
        {
            IntPtr vista = VistaAmbiente();
            if (vista == IntPtr.Zero) return;
            IntPtr lista = FindWindowEx(vista, IntPtr.Zero, "SysListView32", null);
            if (lista != IntPtr.Zero) ShowWindow(lista, mostrar ? 5 : 0);
        }

        /// <summary>Prende a janela ao ambiente de trabalho: fora do Alt+Tab e visível com Win+D.</summary>
        public static void PrenderAoAmbiente(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            SetWindowLongPtr(h, -20, new IntPtr(GetWindowLongPtr(h, -20).ToInt64() | 0x80));
            SetWindowLongPtr(h, -8, FindWindow("Progman", null));
            SetWindowPos(h, Fundo, 0, 0, 0, 0, 0x13);
            Blur(h);
            HwndSource.FromHwnd(h).AddHook(ManterNoFundo);
        }

        static IntPtr ManterNoFundo(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool tratado)
        {
            if (msg == 5)
            {
                // Outros programas podem minimizar tudo. Presa ao ambiente de trabalho, a janela viraria
                // uma barrinha no fundo do ecrã; assim fica só invisível até ser reposta.
                int oculta = w.ToInt64() == 1 ? 1 : 0;
                DwmSetWindowAttribute(h, 13, ref oculta, 4);
            }
            if (msg == 0x46)
            {
                WINDOWPOS p = (WINDOWPOS)Marshal.PtrToStructure(l, typeof(WINDOWPOS));
                if ((p.flags & 4) == 0) { p.after = Fundo; Marshal.StructureToPtr(p, l, false); }
            }
            return IntPtr.Zero;
        }

        public static BitmapSource Imagem(string caminho, int px)
        {
            IntPtr hbm = IntPtr.Zero;
            try
            {
                IShellItemImageFactory f;
                SHCreateItemFromParsingName(caminho, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
                SIZE s; s.cx = px; s.cy = px;
                if (f.GetImage(s, 0, out hbm) != 0) return null;
                BitmapSource b = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                b.Freeze();
                return b;
            }
            catch (Exception) { return null; }
            finally { if (hbm != IntPtr.Zero) DeleteObject(hbm); }
        }
    }
}
