using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Reflection;

[assembly: AssemblyTitle("四象限便利贴")]
[assembly: AssemblyDescription("置顶四象限清单、完成归档与悬浮球")]
[assembly: AssemblyVersion("2.0.3.0")]
[assembly: AssemblyFileVersion("2.0.3.0")]

namespace QuadrantNotes
{
    public static class UI
    {
        public static Brush Brush(string value) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); }
        public static TextBlock Text(string text, double size, string color)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = Brush(color), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        }
        public static TextBox Editor(string value, string name, bool multiline)
        {
            var box = new TextBox {
                Text = value, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0),
                FontSize = 12, Foreground = Brush("#48534D"), AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalContentAlignment = VerticalAlignment.Center, SelectionBrush = Brush("#BCD3C4"), SelectionOpacity = 0.65,
                CaretBrush = Brush("#374A3D"), MinHeight = 24, UndoLimit = 100, SpellCheck = { IsEnabled = false }
            };
            var template = new ControlTemplate(typeof(TextBox));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var host = new FrameworkElementFactory(typeof(ScrollViewer)); host.Name = "PART_ContentHost";
            host.SetValue(UIElement.FocusableProperty, false);
            border.AppendChild(host); template.VisualTree = border; box.Template = template;
            ClipboardEditing.Attach(box);
            TextBlock.SetLineHeight(box, 22);
            AutomationProperties.SetName(box, name); AutomationProperties.SetAutomationId(box, name);
            return box;
        }
        public static Button Button(string text, string name, double width)
        {
            var button = new Button { Content = text, ToolTip = name, Width = width, Height = 30, FontSize = 11, Margin = new Thickness(2,0,0,0),
                BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = Brush("#69736C"), Cursor = Cursors.Hand };
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border)); border.Name = "ButtonBorder";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter); template.VisualTree = border;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Brush("#E5EBE1"), "ButtonBorder")); template.Triggers.Add(hover);
            button.Template = template; AutomationProperties.SetName(button, name); AutomationProperties.SetAutomationId(button, name);
            return button;
        }
        public static ImageSource Icon()
        {
            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Brush("#405849"), null, new RectangleGeometry(new Rect(0,0,64,64),14,14)));
            string[] colors = { "#EBB4A8", "#BDD7BF", "#E5CCA0", "#CBC9DD" };
            for (int i=0;i<4;i++) drawing.Children.Add(new GeometryDrawing(Brush(colors[i]),null,new RectangleGeometry(new Rect(11+i%2*23,11+i/2*23,19,19),4,4)));
            var image = new DrawingImage(drawing); image.Freeze(); return image;
        }
    }

    public sealed class NotesWindow : Window
    {
        private readonly NoteStore store;
        private readonly NoteState model;
        private readonly DispatcherTimer saveTimer;
        private readonly string diagnosticPath;
        private readonly Grid cards;
        private readonly Grid archivePage;
        private readonly StackPanel archiveList;
        private readonly TextBlock archiveSummary;
        private readonly ComboBox archiveFilter;
        private readonly TextBlock saveStatus;
        private readonly TextBlock hint;
        private readonly Button archiveButton;
        private readonly Button undoButton;
        private readonly Button pinButton;
        private readonly StackPanel[] taskLists = new StackPanel[4];
        private readonly TextBox[] draftBoxes = new TextBox[4];
        private readonly TextBlock[] countLabels = new TextBlock[4];
        private bool ready, dirty, closing, exitRequested;
        private string lastSaveError;
        private Action undo;
        public BubbleWindow Bubble { get; private set; }

        public NotesWindow(NoteStore noteStore, string diagnostics)
        {
            store = noteStore; diagnosticPath = diagnostics; model = store.Load();
            bool startCollapsed = model.IsBubble; model.IsBubble = false;
            Title = "四象限便利贴"; Width = Math.Max(560,Math.Min(model.Width,1800)); Height = Math.Max(460,Math.Min(model.Height,1400));
            MinWidth = 560; MinHeight = 460; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize;
            Background = UI.Brush("#FAF9F6"); FontFamily = new FontFamily("Microsoft YaHei UI");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display); UseLayoutRounding = true; SnapsToDevicePixels = true;
            model.Pinned=true;Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen; Icon = UI.Icon();
            DesktopVisibility.Attach(this);
            WindowChrome.SetWindowChrome(this,new WindowChrome { CaptionHeight=0,CornerRadius=new CornerRadius(12),GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false });
            RestorePosition();
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            saveTimer.Tick += delegate { saveTimer.Stop(); SaveNow(); };

            var frame = new Border { BorderBrush=UI.Brush("#D8D6D0"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(11),Background=Background };
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height=new GridLength(62) }); page.RowDefinitions.Add(new RowDefinition()); page.RowDefinitions.Add(new RowDefinition { Height=new GridLength(40) });
            frame.Child=page; Content=frame;
            page.PreviewMouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) {
                if (e.ClickCount==2 && !IsInteractive(e.OriginalSource as DependencyObject)) { CollapseToBubble(); e.Handled=true; }
            };
            var header = new Grid { Background=Brushes.Transparent,Margin=new Thickness(18,0,10,0),ToolTip="双击顶部或空白处收为悬浮球" };
            header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            header.MouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) { if (!e.Handled && e.ButtonState==MouseButtonState.Pressed) { DragMove(); e.Handled=true; } };
            var branding = new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            branding.Children.Add(new Image { Source=Icon,Width=26,Height=26,Margin=new Thickness(0,0,10,0) });
            var brandingText = new StackPanel(); var title = UI.Text("四象限便利贴",16,"#343C3B"); title.FontWeight=FontWeights.SemiBold;
            brandingText.Children.Add(title); var tagline=UI.Text("把时间留给重要的事",10,"#8B918C"); tagline.Margin=new Thickness(0,3,0,0); brandingText.Children.Add(tagline);
            branding.Children.Add(brandingText); header.Children.Add(branding);
            var controls = new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            pinButton=UI.Button("","始终置顶",78);pinButton.IsHitTestVisible=false;pinButton.Focusable=false;UpdatePin();
            controls.Children.Add(pinButton);
            Button collapse=UI.Button("◉","收为悬浮球",30); collapse.FontSize=17; collapse.Click+=delegate { CollapseToBubble(); }; controls.Children.Add(collapse);
            Button minimize=UI.Button("−","最小化",30); minimize.FontSize=20; minimize.Click+=delegate { SaveNow(); WindowState=WindowState.Minimized; }; controls.Children.Add(minimize);
            Button close=UI.Button("×","收为悬浮球（右键球退出）",30); close.FontSize=21; close.Click+=delegate { CollapseToBubble(); }; controls.Children.Add(close);
            Grid.SetColumn(controls,1); header.Children.Add(controls); page.Children.Add(header);

            cards = new Grid { Margin=new Thickness(12,0,12,0) };
            cards.ColumnDefinitions.Add(new ColumnDefinition()); cards.ColumnDefinitions.Add(new ColumnDefinition());
            cards.RowDefinitions.Add(new RowDefinition()); cards.RowDefinitions.Add(new RowDefinition());
            for(int i=0;i<4;i++) { Border card=CreateCard(i); Grid.SetRow(card,i/2);Grid.SetColumn(card,i%2);cards.Children.Add(card); }
            Grid.SetRow(cards,1); page.Children.Add(cards);

            archivePage = new Grid { Margin=new Thickness(18,0,18,0),Visibility=Visibility.Collapsed };
            archivePage.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto }); archivePage.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto }); archivePage.RowDefinitions.Add(new RowDefinition());
            var archiveHeader=new DockPanel { Margin=new Thickness(0,0,0,10) };
            Button back=UI.Button("← 返回四象限","返回四象限",105); back.Click+=delegate { ShowArchive(false); }; DockPanel.SetDock(back,Dock.Right); archiveHeader.Children.Add(back);
            var archiveTitle=UI.Text("已完成",21,"#3E5847"); archiveTitle.FontWeight=FontWeights.SemiBold; archiveHeader.Children.Add(archiveTitle);archivePage.Children.Add(archiveHeader);
            var filterRow=new DockPanel { Margin=new Thickness(0,0,0,12) };
            archiveFilter=new ComboBox { Width=145,Height=28,FontSize=11,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0) };
            archiveFilter.Items.Add("全部象限"); foreach(string label in Labels.Titles) archiveFilter.Items.Add(label);archiveFilter.SelectedIndex=0;
            AutomationProperties.SetName(archiveFilter,"按象限筛选归档");
            archiveFilter.SelectionChanged+=delegate { if(ready) RefreshArchive(); };
            DockPanel.SetDock(archiveFilter,Dock.Right);filterRow.Children.Add(archiveFilter);
            archiveSummary=UI.Text("",11,"#829081");filterRow.Children.Add(archiveSummary);Grid.SetRow(filterRow,1);archivePage.Children.Add(filterRow);
            archiveList=new StackPanel();var archiveScroll=new ScrollViewer { Content=archiveList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            Grid.SetRow(archiveScroll,2);archivePage.Children.Add(archiveScroll);Grid.SetRow(archivePage,1);page.Children.Add(archivePage);

            var footer=new Grid { Margin=new Thickness(14,0,14,0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto }); footer.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto }); footer.ColumnDefinitions.Add(new ColumnDefinition()); footer.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            archiveButton=UI.Button("","查看已完成归档",110);archiveButton.Background=UI.Brush("#EAF0E6");archiveButton.Foreground=UI.Brush("#4E7657");archiveButton.Click+=delegate { ShowArchive(archivePage.Visibility!=Visibility.Visible); };footer.Children.Add(archiveButton);
            undoButton=UI.Button("撤销","撤销上一次事项操作",42);undoButton.Visibility=Visibility.Collapsed;undoButton.Click+=delegate { UndoLast(); };Grid.SetColumn(undoButton,1);footer.Children.Add(undoButton);
            hint=UI.Text("双击顶部收起",10,"#92958E");hint.Margin=new Thickness(10,0,8,0);hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;Grid.SetColumn(hint,2);footer.Children.Add(hint);
            saveStatus=UI.Text(store.RecoveryMessage??"本地自动保存",10,"#7D8C7C");Grid.SetColumn(saveStatus,3);footer.Children.Add(saveStatus);
            Grid.SetRow(footer,2);page.Children.Add(footer);UpdateCounts();

            SourceInitialized+=delegate { int round=2;try { Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,33,ref round,sizeof(int)); }catch(DllNotFoundException){}catch(EntryPointNotFoundException){} };
            Loaded+=delegate {
                ready=true; CaptureGeometry();
                if(!File.Exists(store.FilePath)||store.RecoveryMessage!=null||store.NeedsMigration) { dirty=true;SaveNow(); }
                if(startCollapsed) { startCollapsed=false;Dispatcher.BeginInvoke(new Action(CollapseToBubble)); }
                WriteDiagnostics();
            };
            LocationChanged+=delegate { if(ready&&IsVisible&&!model.IsBubble&&WindowState==WindowState.Normal) { CaptureGeometry();Changed(); } };
            SizeChanged+=delegate { if(ready&&IsVisible&&!model.IsBubble&&WindowState==WindowState.Normal) { CaptureGeometry();Changed(); } };
            Deactivated+=delegate { if(ready) SaveNow(); };
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if(!exitRequested&&!Dispatcher.HasShutdownStarted) {
                    e.Cancel=true;
                    Dispatcher.BeginInvoke(new Action(CollapseToBubble));
                    return;
                }
                if(!SaveNow()) { exitRequested=false;e.Cancel=true;MessageBox.Show(this,"内容尚未保存，窗口会保持打开。\n\n"+lastSaveError+"\n\n请先复制文字保存，再检查文件夹权限。","暂时无法保存",MessageBoxButton.OK,MessageBoxImage.Warning); }
                else closing=true;
            };
            Closed+=delegate { if(Bubble!=null) Bubble.CloseForExit(); };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if((Keyboard.Modifiers&ModifierKeys.Control)!=0 && e.Key==Key.S) { SaveNow();e.Handled=true; }
                if((Keyboard.Modifiers&ModifierKeys.Control)!=0 && e.Key==Key.Z && !(Keyboard.FocusedElement is TextBox)) { UndoLast();e.Handled=true; }
            };
        }

        private Border CreateCard(int index)
        {
            var card=new Border { Background=UI.Brush(Labels.Backgrounds[index]),BorderBrush=UI.Brush(Labels.Outlines[index]),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(13,11,13,9),
                Margin=new Thickness(index%2==0?0:5,index<2?0:5,index%2==0?5:0,index<2?5:0) };
            var grid=new Grid();grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });grid.RowDefinitions.Add(new RowDefinition());grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
            var labels=new StackPanel();var heading=new DockPanel();
            countLabels[index]=UI.Text("",10,Labels.Accents[index]);DockPanel.SetDock(countLabels[index],Dock.Right);heading.Children.Add(countLabels[index]);
            var title=UI.Text("0"+(index+1)+"   "+Labels.Titles[index],15,Labels.Accents[index]);title.FontWeight=FontWeights.SemiBold;AutomationProperties.SetName(title,"象限"+(index+1)+"固定标题");heading.Children.Add(title);labels.Children.Add(heading);
            var strategy=UI.Text(Labels.Strategies[index],11,Labels.Accents[index]);strategy.Margin=new Thickness(0,5,0,0);labels.Children.Add(strategy);
            var description=UI.Text(Labels.Descriptions[index],11,"#738075");description.Margin=new Thickness(0,10,0,9);labels.Children.Add(description);grid.Children.Add(labels);
            taskLists[index]=new StackPanel();var scroll=new ScrollViewer { Content=taskLists[index],VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,0,5) };
            Grid.SetRow(scroll,1);grid.Children.Add(scroll);RefreshTasks(index);
            var inputBorder=new Border { BorderBrush=UI.Brush(Labels.Outlines[index]),BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(0,6,0,0) };
            var inputRow=new Grid();inputRow.ColumnDefinitions.Add(new ColumnDefinition());inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(30) });
            var inputSlot=new Grid();TextBox input=UI.Editor(model.Quadrants[index].Draft,"象限"+(index+1)+"新增事项",false);draftBoxes[index]=input;
            input.MaxHeight=44;input.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            var placeholder=UI.Text("添加事项，回车确认",11,"#A0A69E");placeholder.IsHitTestVisible=false;placeholder.Visibility=string.IsNullOrEmpty(input.Text)?Visibility.Visible:Visibility.Collapsed;
            input.TextChanged+=delegate { model.Quadrants[index].Draft=input.Text;placeholder.Visibility=string.IsNullOrEmpty(input.Text)?Visibility.Visible:Visibility.Collapsed;Changed(); };
            input.KeyDown+=delegate(object sender,KeyEventArgs e) { if(e.Key==Key.Enter) { AddDraft(index);e.Handled=true; } };
            inputSlot.Children.Add(input);inputSlot.Children.Add(placeholder);inputRow.Children.Add(inputSlot);
            Button add=UI.Button("+","添加到象限"+(index+1),28);add.FontSize=20;add.Foreground=UI.Brush(Labels.Accents[index]);add.Click+=delegate { AddDraft(index); };Grid.SetColumn(add,1);inputRow.Children.Add(add);
            inputBorder.Child=inputRow;Grid.SetRow(inputBorder,2);grid.Children.Add(inputBorder);card.Child=grid;return card;
        }
        private void RefreshTasks(int index)
        {
            StackPanel list=taskLists[index];list.Children.Clear();
            if(model.Quadrants[index].Items.Count==0) { var empty=UI.Text("暂无事项，给重要的事留点空间。",11,"#A2AA9F");empty.Margin=new Thickness(0,8,0,0);list.Children.Add(empty);return; }
            foreach(TaskItem task in model.Quadrants[index].Items) {
                TaskItem current=task;
                var row=new Grid { Margin=new Thickness(0,2,0,2) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(24) });row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(26) });
                var complete=new CheckBox { VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(1,7,4,0),Cursor=Cursors.Hand,ToolTip="标记完成并归档",Focusable=true };
                AutomationProperties.SetName(complete,"完成："+current.Text);AutomationProperties.SetAutomationId(complete,"complete-"+current.Id);
                complete.Checked+=delegate { CompleteItem(index,current.Id); };row.Children.Add(complete);
                TextBox edit=UI.Editor(current.Text,"事项："+current.Text,true);edit.MaxHeight=110;AutomationProperties.SetAutomationId(edit,"task-"+current.Id);
                edit.TextChanged+=delegate { current.Text=edit.Text;AutomationProperties.SetName(complete,"完成："+current.Text);Changed(); };
                Grid.SetColumn(edit,1);row.Children.Add(edit);
                Button delete=UI.Button("×","删除："+current.Text,24);delete.FontSize=17;delete.Height=27;delete.VerticalAlignment=VerticalAlignment.Top;delete.Foreground=UI.Brush("#B29A91");AutomationProperties.SetAutomationId(delete,"delete-"+current.Id);
                delete.Click+=delegate { DeleteItem(index,current.Id); };Grid.SetColumn(delete,2);row.Children.Add(delete);list.Children.Add(row);
            }
        }
        public void AddDraft(int index)
        {
            string[] lines=(draftBoxes[index].Text??"").Split(new[] { "\r\n","\n","\r" },StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
            if(lines.Length==0) { draftBoxes[index].Focus();return; }
            foreach(string line in lines) model.Quadrants[index].Items.Add(TaskItem.Create(line));
            draftBoxes[index].Text="";RefreshTasks(index);UpdateCounts();Changed();SaveNow();draftBoxes[index].Focus();
        }
        public void CompleteItem(int index,string id)
        {
            var items=model.Quadrants[index].Items;TaskItem item=items.FirstOrDefault(x=>x.Id==id);if(item==null)return;
            int position=items.IndexOf(item);items.Remove(item);
            var completed=new CompletedItem { Id=item.Id,Text=item.Text,QuadrantIndex=index,QuadrantTitle=Labels.Titles[index],CompletedAt=DateTimeOffset.Now.ToString("o") };
            model.Archive.Add(completed);
            undo=delegate { model.Archive.Remove(completed);items.Insert(Math.Min(position,items.Count),item); };
            AfterAction(index,"已完成，已移入归档");
        }
        public void DeleteItem(int index,string id)
        {
            var items=model.Quadrants[index].Items;TaskItem item=items.FirstOrDefault(x=>x.Id==id);if(item==null)return;
            int position=items.IndexOf(item);items.Remove(item);
            undo=delegate { items.Insert(Math.Min(position,items.Count),item); };
            AfterAction(index,"已删除事项，可撤销");
        }
        public void RestoreItem(string id)
        {
            CompletedItem entry=model.Archive.FirstOrDefault(x=>x.Id==id);if(entry==null)return;
            model.Archive.Remove(entry);var item=new TaskItem { Id=entry.Id,Text=entry.Text };model.Quadrants[entry.QuadrantIndex].Items.Add(item);
            undo=delegate { entry.Text=item.Text;model.Quadrants[entry.QuadrantIndex].Items.Remove(item);model.Archive.Add(entry); };
            AfterAction(entry.QuadrantIndex,"已恢复到原象限");
        }
        public void DeleteArchive(string id)
        {
            CompletedItem entry=model.Archive.FirstOrDefault(x=>x.Id==id);if(entry==null)return;
            model.Archive.Remove(entry);undo=delegate { model.Archive.Add(entry); };AfterAction(-1,"已删除归档，可撤销");
        }
        public void UndoLast()
        {
            if(undo==null)return;Action action=undo;undo=null;action();
            for(int i=0;i<4;i++)RefreshTasks(i);UpdateCounts();if(archivePage.Visibility==Visibility.Visible)RefreshArchive();
            undoButton.Visibility=Visibility.Collapsed;hint.Text="已撤销上一次操作";Changed();SaveNow();
        }
        private void AfterAction(int index,string message)
        {
            if(index>=0)RefreshTasks(index);UpdateCounts();if(archivePage.Visibility==Visibility.Visible)RefreshArchive();
            hint.Text=message;undoButton.Visibility=Visibility.Visible;Changed();SaveNow();
        }
        private void UpdateCounts()
        {
            for(int i=0;i<4;i++)countLabels[i].Text=model.Quadrants[i].Items.Count+" 项";
            archiveButton.Content="✓ 已完成  "+model.Archive.Count;
            if(Bubble!=null)Bubble.SetCount(model.Quadrants.Sum(q=>q.Items.Count));
        }
        public void ShowArchive(bool show)
        {
            cards.Visibility=show?Visibility.Collapsed:Visibility.Visible;archivePage.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            if(show)RefreshArchive();
        }
        private void RefreshArchive()
        {
            archiveList.Children.Clear();int today=model.Archive.Count(a=>a.LocalTime().Date==DateTime.Today);
            archiveSummary.Text="累计完成 "+model.Archive.Count+" 项 · 今天 "+today+" 项";
            int filter=archiveFilter.SelectedIndex-1;
            var entries=model.Archive.Where(a=>filter<0||a.QuadrantIndex==filter).OrderByDescending(a=>a.LocalTime()).ToList();
            if(entries.Count==0) {
                var empty=UI.Text("完成的事情，会留在这里。",17,"#83917E");empty.HorizontalAlignment=HorizontalAlignment.Center;empty.Margin=new Thickness(0,65,0,10);archiveList.Children.Add(empty);
                var detail=UI.Text("勾选事项后自动归档，随时回看或恢复。",12,"#9CA498");detail.HorizontalAlignment=HorizontalAlignment.Center;archiveList.Children.Add(detail);return;
            }
            foreach(var group in entries.GroupBy(a=>a.LocalTime().Date)) {
                string date=group.Key==DateTime.Today?"今天":(group.Key==DateTime.MinValue?"较早完成":group.Key.ToString("yyyy年M月d日"));
                var day=UI.Text(date+"  ·  "+group.Count()+" 项",12,"#71816C");day.FontWeight=FontWeights.SemiBold;day.Margin=new Thickness(0,9,0,8);archiveList.Children.Add(day);
                foreach(CompletedItem entry in group) {
                    CompletedItem current=entry;int q=current.QuadrantIndex;
                    var border=new Border { Background=Brushes.White,BorderBrush=UI.Brush("#E2E6DC"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(12,10,8,10),Margin=new Thickness(0,0,4,7) };
                    var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
                    var copy=new StackPanel();var badge=UI.Text("✓  "+Labels.Titles[q]+"  ·  "+current.LocalTime().ToString("HH:mm"),10,Labels.Accents[q]);copy.Children.Add(badge);
                    var content=UI.Text(current.Text,13,"#48564C");content.Margin=new Thickness(0,6,12,0);AutomationProperties.SetName(content,"已完成事项："+current.Text);copy.Children.Add(content);row.Children.Add(copy);
                    var actions=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
                    Button restore=UI.Button("恢复","恢复："+current.Text,42);AutomationProperties.SetAutomationId(restore,"restore-"+current.Id);restore.Click+=delegate { RestoreItem(current.Id); };actions.Children.Add(restore);
                    Button delete=UI.Button("×","删除归档："+current.Text,26);delete.FontSize=17;AutomationProperties.SetAutomationId(delete,"archive-delete-"+current.Id);delete.Click+=delegate { DeleteArchive(current.Id); };actions.Children.Add(delete);
                    Grid.SetColumn(actions,1);row.Children.Add(actions);border.Child=row;archiveList.Children.Add(border);
                }
            }
        }
        public void CollapseToBubble()
        {
            if(model.IsBubble||closing)return;CaptureGeometry();model.IsBubble=true;
            if(Bubble==null) Bubble=new BubbleWindow(BringBack,ExitApp,delegate(double x,double y) { model.HasBubblePosition=true;model.BubbleLeft=x;model.BubbleTop=y;Changed();SaveNow(); });
            double left=model.HasBubblePosition?model.BubbleLeft:Left+Width-76;
            double top=model.HasBubblePosition?model.BubbleTop:Top+10;
            Bubble.Place(left,top);Bubble.SetCount(model.Quadrants.Sum(q=>q.Items.Count));
            Changed();if(!SaveNow()) { model.IsBubble=false;return; }
            Bubble.Show();Hide();WriteDiagnostics();
        }
        public void BringBack()
        {
            if(closing)return;
            Topmost=true;model.Pinned=true;
            model.IsBubble=false;if(Bubble!=null)Bubble.Hide();
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Show();Activate();Changed();SaveNow();
        }
        public void ExitApp() { exitRequested=true;Close(); }
        public void PrepareSessionEnd() { exitRequested=true;SaveNow(); }
        private static bool IsInteractive(DependencyObject source)
        {
            while(source!=null) {
                if(source is TextBoxBase||source is ButtonBase||source is ScrollBar||source is ComboBox||source is MenuItem)return true;
                source=source is Visual?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source);
            }
            return false;
        }
        private void UpdatePin() { pinButton.Content=Topmost?"● 已置顶":"○ 置顶";pinButton.Foreground=UI.Brush(Topmost?"#4E7657":"#7D837D");pinButton.Background=Topmost?UI.Brush("#EAF0E6"):Brushes.Transparent; }
        private void RestorePosition()
        {
            if(double.IsNaN(model.Left)||double.IsInfinity(model.Left)||double.IsNaN(model.Top)||double.IsInfinity(model.Top))return;
            if(model.Left+80>SystemParameters.VirtualScreenLeft&&model.Left<SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth-80&&model.Top+30>SystemParameters.VirtualScreenTop&&model.Top<SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight-40) {
                WindowStartupLocation=WindowStartupLocation.Manual;Left=model.Left;Top=model.Top;
            }
        }
        private void CaptureGeometry() { model.Left=Left;model.Top=Top;model.Width=ActualWidth>0?ActualWidth:Width;model.Height=ActualHeight>0?ActualHeight:Height; }
        private void Changed()
        {
            if(!ready)return;dirty=true;saveStatus.Text="正在保存…";saveStatus.Foreground=UI.Brush("#8E917F");saveTimer.Stop();saveTimer.Start();
        }
        private bool SaveNow()
        {
            saveTimer.Stop();if(!dirty){WriteDiagnostics();return true;}
            try { store.Save(model);dirty=false;lastSaveError=null;saveStatus.Text=store.RecoveryMessage??"✓ 已保存";saveStatus.Foreground=UI.Brush("#7D8C7C");saveStatus.ToolTip=null;WriteDiagnostics();return true; }
            catch(Exception ex){lastSaveError=ex.Message;saveStatus.Text="保存失败";saveStatus.Foreground=UI.Brush("#BE5448");saveStatus.ToolTip=ex.Message;return false;}
        }
        private void WriteDiagnostics()
        {
            if(string.IsNullOrEmpty(diagnosticPath)||!ready)return;
            try { var report=new { title=Title,width=ActualWidth,height=ActualHeight,left=Left,top=Top,topmost=Topmost,nativeTopmost=(Native.GetWindowLong(new WindowInteropHelper(this).Handle,-20)&8)!=0,
                dirty=dirty,dataFile=store.FilePath,version="2.0.0",bubble=model.IsBubble,active=model.Quadrants.Sum(q=>q.Items.Count),archived=model.Archive.Count };
                File.WriteAllText(diagnosticPath,new JavaScriptSerializer().Serialize(report),new UTF8Encoding(false)); }catch(IOException){}
        }
    }
    internal static class Native
    {
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd,int index);
    }
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data"),diagnostics=null;
            for(int i=0;i<args.Length;i++) { if(args[i]=="--data-dir"&&i+1<args.Length)data=Path.GetFullPath(args[++i]);else if(args[i]=="--diagnostics"&&i+1<args.Length)diagnostics=Path.GetFullPath(args[++i]); }
            string name;using(SHA256 sha=SHA256.Create())name="Local\\QuadrantNotes-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(data).ToUpperInvariant()))).Replace("-","").Substring(0,24);
            bool first;
            using(Mutex mutex=new Mutex(true,name,out first))using(EventWaitHandle signal=new EventWaitHandle(false,EventResetMode.AutoReset,name+"-activate")) {
                if(!first){signal.Set();return;}
                try {
                    Application app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
                    NotesWindow window=new NotesWindow(new NoteStore(data),diagnostics);
                    app.SessionEnding+=delegate { window.PrepareSessionEnd(); };
                    Thread listener=new Thread(delegate(){while(signal.WaitOne()){if(app.Dispatcher.HasShutdownStarted)return;try{app.Dispatcher.BeginInvoke(new Action(window.BringBack));}catch(InvalidOperationException){return;}}}){IsBackground=true};
                    listener.Start();app.Run(window);
                }catch(Exception ex){Environment.ExitCode=1;MessageBox.Show("四象限便利贴暂时无法打开。\n\n"+ex.Message+"\n\n你的原有数据不会被重置。","四象限便利贴",MessageBoxButton.OK,MessageBoxImage.Error);}
                finally {mutex.ReleaseMutex();}
            }
        }
    }
}
