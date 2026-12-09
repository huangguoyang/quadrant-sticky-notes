using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

namespace QuadrantNotes
{
    public sealed class BubbleWindow : Window
    {
        private readonly TextBlock count;
        private readonly Action expand;
        private readonly Action<double,double> moved;
        private bool shuttingDown;
        private Point? dragStart;
        public BubbleWindow(Action onExpand,Action onExit,Action<double,double> onMove)
        {
            expand=onExpand;moved=onMove;Title="四象限悬浮球";
            Width=68;Height=68;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
            Background=Brushes.Transparent;Topmost=true;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;
            DesktopVisibility.Attach(this);
            FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;SnapsToDevicePixels=true;
            var circle=new Border { Background=UI.Brush("#405849"),BorderBrush=UI.Brush("#C9D7C5"),BorderThickness=new Thickness(1.5),CornerRadius=new CornerRadius(30),Margin=new Thickness(4),Cursor=Cursors.Hand,ToolTip="双击展开四象限 · 拖动移动 · 右键菜单" };
            var content=new StackPanel { VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center };
            content.Children.Add(new Image { Source=UI.Icon(),Width=29,Height=29 });
            count=UI.Text("",10,"#E8F0E2");count.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(count);circle.Child=content;Content=circle;
            AutomationProperties.SetName(circle,"双击展开四象限");
            var menu=new ContextMenu();var open=new MenuItem { Header="展开四象限" };open.Click+=delegate{expand();};menu.Items.Add(open);
            var exit=new MenuItem { Header="退出软件" };exit.Click+=delegate{onExit();};menu.Items.Add(exit);circle.ContextMenu=menu;
            circle.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ClickCount==2){dragStart=null;expand();e.Handled=true;return;}
                dragStart=e.GetPosition(this);e.Handled=true;
            };
            circle.MouseMove+=delegate(object sender,MouseEventArgs e) {
                if(dragStart.HasValue&&e.LeftButton==MouseButtonState.Pressed){Point p=e.GetPosition(this);if(Math.Abs(p.X-dragStart.Value.X)>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-dragStart.Value.Y)>SystemParameters.MinimumVerticalDragDistance){dragStart=null;DragMove();moved(Left,Top);}}
            };
            circle.MouseLeftButtonUp+=delegate { dragStart=null; };
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(!shuttingDown){e.Cancel=true;expand();}};
        }
        public void SetCount(int number){count.Text=number==0?"已清空":number+" 项待办";}
        public void Place(double x,double y)
        {
            double l=SystemParameters.VirtualScreenLeft,t=SystemParameters.VirtualScreenTop;
            if(double.IsNaN(x)||double.IsInfinity(x))x=l+40;if(double.IsNaN(y)||double.IsInfinity(y))y=t+40;
            Left=Math.Max(l,Math.Min(x,l+SystemParameters.VirtualScreenWidth-68));Top=Math.Max(t,Math.Min(y,t+SystemParameters.VirtualScreenHeight-68));
        }
        public void CloseForExit(){shuttingDown=true;Close();}
    }
}
