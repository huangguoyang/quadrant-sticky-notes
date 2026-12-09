using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace QuadrantNotes
{
    internal static class DesktopVisibility
    {
        private const int GWL_STYLE=-16, GWL_EXSTYLE=-20, WS_MINIMIZEBOX=0x00020000;
        private static readonly IntPtr HWND_TOPMOST=new IntPtr(-1);
        [StructLayout(LayoutKind.Sequential)] private struct WindowPosition {
            public IntPtr window,after; public int x,y,width,height; public uint flags;
        }
        private const uint SWP_NOSIZE=1, SWP_NOMOVE=2, SWP_NOZORDER=4, SWP_NOACTIVATE=16, SWP_FRAMECHANGED=32;
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr window,int index,int value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);

        public static void Attach(Window window)
        {
            IntPtr handle=IntPtr.Zero;bool originallyMinimizable=false,closed=false,pending=false;
            HwndSource source=null;
            Action apply=delegate {
                if(handle==IntPtr.Zero||closed)return;
                // Check the HWND, not just WPF's cached Topmost dependency property.
                if(!window.Topmost)window.Topmost=true;
                if((GetWindowLong(handle,GWL_EXSTYLE)&8)==0)
                    SetWindowPos(handle,HWND_TOPMOST,0,0,0,0,SWP_NOSIZE|SWP_NOMOVE|SWP_NOACTIVATE);
                int style=GetWindowLong(handle,GWL_STYLE);
                // Show Desktop minimizes windows with WS_MINIMIZEBOX, even if topmost.
                // Removing this shell affordance leaves our explicit '-' button working.
                int next=window.Topmost?style&~WS_MINIMIZEBOX:
                    (originallyMinimizable?style|WS_MINIMIZEBOX:style&~WS_MINIMIZEBOX);
                if(style!=next) {
                    SetWindowLong(handle,GWL_STYLE,next);
                    SetWindowPos(handle,IntPtr.Zero,0,0,0,0,SWP_NOSIZE|SWP_NOMOVE|SWP_NOZORDER|SWP_NOACTIVATE|SWP_FRAMECHANGED);
                }
                int exclude=window.Topmost?1:0;
                try { DwmSetWindowAttribute(handle,12,ref exclude,sizeof(int)); }
                catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
            };
            Action schedule=delegate {
                if(closed||pending||window.Dispatcher.HasShutdownStarted)return;
                pending=true;
                window.Dispatcher.BeginInvoke(new Action(delegate {pending=false;apply();}),DispatcherPriority.Input);
            };
            HwndSourceHook hook=delegate(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled) {
                // A native z-order update can demote the HWND without changing WPF.Topmost.
                // Preserve all size/position/focus flags, including SWP_NOACTIVATE.
                if(message==0x46&&lParam!=IntPtr.Zero&&!closed) {
                    var pos=(WindowPosition)Marshal.PtrToStructure(lParam,typeof(WindowPosition));
                    if((pos.flags&SWP_NOZORDER)==0&&pos.after!=HWND_TOPMOST) {
                        pos.after=HWND_TOPMOST;Marshal.StructureToPtr(pos,lParam,false);
                    }
                }
                if(message==0x47||message==0x6||message==0x7||message==0x8)schedule();
                return IntPtr.Zero;
            };
            window.SourceInitialized+=delegate {
                handle=new WindowInteropHelper(window).Handle;
                source=HwndSource.FromHwnd(handle);source.AddHook(hook);
                originallyMinimizable=(GetWindowLong(handle,GWL_STYLE)&WS_MINIMIZEBOX)!=0;
                apply();
            };
            window.ContentRendered+=delegate { apply(); };
            window.Activated+=delegate {schedule();};
            window.Deactivated+=delegate {schedule();};
            window.GotKeyboardFocus+=delegate {schedule();};
            // WPF can refresh native styles while restoring/minimizing the window.
            window.StateChanged+=delegate { window.Dispatcher.BeginInvoke(apply,DispatcherPriority.Loaded); };
            var descriptor=DependencyPropertyDescriptor.FromProperty(Window.TopmostProperty,typeof(Window));
            EventHandler changed=delegate { apply(); };
            descriptor.AddValueChanged(window,changed);
            window.Closed+=delegate { closed=true;if(source!=null)source.RemoveHook(hook);descriptor.RemoveValueChanged(window,changed); };
        }
    }
}
