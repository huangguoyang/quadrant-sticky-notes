using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using QuadrantNotes;

class V2Tests
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);checks++;}
    static IEnumerable<T> Elements<T>(DependencyObject root) where T:DependencyObject
    {
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(T x in Elements<T>(VisualTreeHelper.GetChild(root,i)))yield return x;
    }
    static T Named<T>(DependencyObject root,string name) where T:DependencyObject {return Elements<T>(root).Single(x=>AutomationProperties.GetName(x)==name);}
    static T Id<T>(DependencyObject root,string id) where T:DependencyObject {return Elements<T>(root).Single(x=>AutomationProperties.GetAutomationId(x)==id);}
    static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static void Pump(int milliseconds)
    {
        var frame=new DispatcherFrame();var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(milliseconds)};
        timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
    }
    [STAThread]
    static void Main(string[] args)
    {
        string root=Path.Combine(args[0],"v2-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        var serializer=new JavaScriptSerializer();
        var legacy=NoteState.CreateDefault();legacy.Version=1;
        legacy.Quadrants[0].Text=Labels.Descriptions[0]+"\r\n\r\n• 原来的任务 ✅\r\n• 第二项";
        legacy.Quadrants[1].Text="自定义的一整行\r\n下一行";legacy.Quadrants[2].Text="";legacy.Quadrants[3].Text=Labels.Descriptions[3]+"\r\n• 无效加班";
        string legacyRaw=serializer.Serialize(legacy);
        var migration=new NoteStore(Path.Combine(root,"migration"));Directory.CreateDirectory(migration.DirectoryPath);File.WriteAllText(migration.FilePath,legacyRaw,Encoding.UTF8);
        var migrated=migration.Load();
        Check(migration.NeedsMigration&&migrated.Version==2,"v1 schema migrates to v2");
        Check(migrated.Quadrants[0].Items.Count==2&&migrated.Quadrants[0].Items[0].Text=="原来的任务 ✅","migration keeps bullet items without turning explanation into tasks");
        Check(migrated.Quadrants[1].Items.Count==2&&migrated.Quadrants[2].Items.Count==0,"migration preserves plain lines and empty quadrants");
        migration.Save(migrated);Check(File.ReadAllText(Directory.GetFiles(migration.DirectoryPath,"notes-v1-before-upgrade-*.json").Single(),Encoding.UTF8)==legacyRaw,"original v1 document has a permanent backup");
        Check(!migration.NeedsMigration&&migration.Load().Quadrants[0].Items.Count==2,"migration is idempotent");
        migrated.Quadrants[0].Items[0].Text="多行\r\n中文 ✅ \"引号\"";migrated.Quadrants[1].Draft="未按回车的草稿";migration.Save(migrated);
        Check(migration.Load().Quadrants[0].Items[0].Text==migrated.Quadrants[0].Items[0].Text&&migration.Load().Quadrants[1].Draft=="未按回车的草稿","Unicode multiline and unfinished drafts persist");
        migrated.Quadrants[0].Items[0].Text=new string('测',120000);migration.Save(migrated);Check(migration.Load().Quadrants[0].Items[0].Text.Length==120000,"long task is not truncated");
        File.WriteAllText(migration.FilePath,"broken json",Encoding.UTF8);var recovered=migration.Load();Check(recovered.Quadrants[0].Items[0].Text.StartsWith("多行")&&Directory.GetFiles(migration.DirectoryPath,"notes-unreadable-*.json").Length==1,"corrupt primary recovers backup and preserves original");
        string backup=File.ReadAllText(migration.FilePath+".bak");migration.Save(recovered);Check(File.ReadAllText(migration.FilePath+".bak")==backup,"recovery does not overwrite good backup with corrupt text");
        var invalid=new NoteStore(Path.Combine(root,"invalid"));Directory.CreateDirectory(invalid.DirectoryPath);File.WriteAllText(invalid.FilePath,"{\"Version\":99}");bool rejected=false;try{invalid.Load();}catch(InvalidDataException){rejected=true;}Check(rejected,"future or invalid data is not silently reset");

        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};var store=new NoteStore(Path.Combine(root,"window"));var window=new NotesWindow(store,null);
        window.Show();window.UpdateLayout();Pump(30);
        Check(window.Topmost&&(GetWindowLong(new WindowInteropHelper(window).Handle,-20)&8)!=0,"main window is natively topmost");
        Check((GetWindowLong(new WindowInteropHelper(window).Handle,-16)&0x20000)==0,"pinned main window excludes the shell minimize-all affordance");
        var pinStatus=Named<Button>(window,"始终置顶");
        Check(!pinStatus.IsHitTestVisible&&!pinStatus.Focusable,"pinned status is an indicator rather than a toggle");
        Click(pinStatus);Check(window.Topmost,"clicking pin status cannot turn off always-on-top");
        Check(!Elements<TextBox>(window).Any(b=>Labels.Titles.Contains(b.Text)||Labels.Strategies.Contains(b.Text)||Labels.Descriptions.Contains(b.Text)),"all title strategy and explanatory labels are noneditable");
        Check(Elements<CheckBox>(window).Count()==8,"each initial item has a completion checkbox");
        var draft=Named<TextBox>(window,"象限2新增事项");
        var hwnd=new WindowInteropHelper(window).Handle;
        SetWindowPos(hwnd,new IntPtr(-2),0,0,0,0,1|2|16);Pump(30);
        Check((GetWindowLong(hwnd,-20)&8)!=0,"native demotion cannot silently remove topmost while WPF flag remains true");
        window.Activate();draft.Focus();draft.Text="焦点输入测试";Pump(30);
        Check((GetWindowLong(hwnd,-20)&8)!=0&&draft.IsKeyboardFocused,"typing in add editor keeps native topmost and keyboard focus");
        var competitor=new Window {Title="Isolated focus regression window",Width=180,Height=100,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        competitor.Show();competitor.Activate();Pump(60);
        var otherHwnd=new WindowInteropHelper(competitor).Handle;
        Check(GetForegroundWindow()==otherHwnd,"topmost repair does not steal focus from another app window");
        Check((GetWindowLong(hwnd,-20)&8)!=0,"switching to another window retains native topmost");
        competitor.Close();window.Activate();draft.Focus();draft.Clear();Pump(30);
        Check(draft.ContextMenu.Items.OfType<MenuItem>().Any(x=>x.Command==ApplicationCommands.Paste&&x.CommandTarget==draft),"add editor has an explicitly targeted Paste menu");
        Check(draft.InputBindings.OfType<KeyBinding>().Any(x=>x.Key==Key.V&&x.Modifiers==ModifierKeys.Control&&x.CommandTarget==draft),"Ctrl+V targets the add editor");
        draft.Text="前缀-替换-后缀";draft.Select(3,2);ClipboardEditing.PasteText(draft,"中文 ✅");
        Check(draft.Text=="前缀-中文 ✅-后缀","paste inserts Unicode and replaces only selected text");
        draft.Undo();Check(draft.Text=="前缀-替换-后缀","pasted text supports normal text undo");
        draft.Clear();ClipboardEditing.PasteText(draft,"第一条\r\n第二条\r\n\r\n第三条");
        Check(draft.Text.Contains("第三条"),"compact add editor retains every pasted line");
        var pasteData=new DataObject();var oldClipboard=Clipboard.GetDataObject();
        if(oldClipboard!=null)foreach(string format in oldClipboard.GetFormats(false)) { try { var value=oldClipboard.GetData(format,false);if(value!=null)pasteData.SetData(format,value); } catch {} }
        try {
            Clipboard.SetText("实际剪贴板第一行\r\n实际剪贴板第二行",TextDataFormat.UnicodeText);
            draft.SelectAll();ApplicationCommands.Paste.Execute(null,draft);
            Check(draft.Text.Contains("实际剪贴板第二行"),"real clipboard Paste command preserves multiple lines");
            draft.SelectAll();ApplicationCommands.Copy.Execute(null,draft);
            Check(Clipboard.GetText()==draft.Text,"real clipboard Copy command copies selected text");
            ApplicationCommands.Cut.Execute(null,draft);Check(draft.Text=="","real clipboard Cut removes selected text");
        } finally {if(pasteData.GetFormats(false).Length>0)Clipboard.SetDataObject(pasteData,true);else Clipboard.Clear();}
        draft.Clear();ClipboardEditing.PasteText(draft,"第一条\r\n第二条\r\n\r\n第三条");window.AddDraft(1);
        Check(store.Load().Quadrants[1].Items.Count==5&&store.Load().Quadrants[1].Items.Last().Text=="第三条","Enter/add splits a multiline paste into three tasks");
        Named<TextBox>(window,"象限1新增事项").Text="待交付方案 ✅";Click(Named<Button>(window,"添加到象限1"));
        var state=store.Load();var newItem=state.Quadrants[0].Items.Last();Check(state.Quadrants[0].Items.Count==3&&newItem.Text=="待交付方案 ✅","add control creates independent task");
        Id<TextBox>(window,"task-"+newItem.Id).Text="刚修改的方案\r\n细节也保留";
        Id<CheckBox>(window,"complete-"+newItem.Id).IsChecked=true;
        state=store.Load();Check(state.Quadrants[0].Items.Count==2&&state.Archive.Single().Text=="刚修改的方案\r\n细节也保留","checking completes latest edited text and removes active task");
        var second=state.Quadrants[1].Items[0];Id<CheckBox>(window,"complete-"+second.Id).IsChecked=true;
        state=store.Load();Check(state.Archive.Count==2&&state.Archive.Select(x=>x.QuadrantIndex).Distinct().Count()==2&&state.Archive.All(x=>x.LocalTime().Date==DateTime.Today),"multiple quadrants share timestamped archive");
        window.CompleteItem(0,newItem.Id);Check(store.Load().Archive.Count==2,"repeat completion cannot duplicate archives");
        Click(Named<Button>(window,"查看已完成归档"));window.UpdateLayout();
        Check(Elements<TextBlock>(window).Count(x=>AutomationProperties.GetName(x).StartsWith("已完成事项："))==2,"archive shows completed contents");
        Named<ComboBox>(window,"按象限筛选归档").SelectedIndex=1;window.UpdateLayout();
        Check(Elements<TextBlock>(window).Count(x=>AutomationProperties.GetName(x).StartsWith("已完成事项："))==1,"archive quadrant filtering works");
        Named<ComboBox>(window,"按象限筛选归档").SelectedIndex=0;window.UpdateLayout();
        Click(Id<Button>(window,"restore-"+newItem.Id));Check(store.Load().Archive.Count==1&&store.Load().Quadrants[0].Items.Any(x=>x.Id==newItem.Id),"restore returns a completed task to its own quadrant");
        Click(Named<Button>(window,"撤销上一次事项操作"));Check(store.Load().Archive.Count==2,"restore can be undone");
        Click(Id<Button>(window,"archive-delete-"+newItem.Id));Check(store.Load().Archive.Count==1,"archive cross removes only selected entry");
        Click(Named<Button>(window,"撤销上一次事项操作"));Check(store.Load().Archive.Count==2,"archive deletion can be undone");
        Click(Named<Button>(window,"返回四象限"));window.UpdateLayout();
        var victim=store.Load().Quadrants[2].Items[0];Click(Id<Button>(window,"delete-"+victim.Id));Check(store.Load().Quadrants[2].Items.Count==1&&store.Load().Archive.Count==2,"active cross deletes without marking complete");
        Click(Named<Button>(window,"撤销上一次事项操作"));Check(store.Load().Quadrants[2].Items[0].Id==victim.Id,"undo deletion restores item at original position");
        Named<TextBox>(window,"象限4新增事项").Text="保留未提交草稿";Pump(500);Check(store.Load().Quadrants[3].Draft=="保留未提交草稿","draft autosaves without pressing add");
        window.Width=560;window.Height=460;window.UpdateLayout();
        Check(Elements<Button>(window).Where(x=>x.IsVisible&&new[]{"始终置顶","收为悬浮球","最小化","收为悬浮球（右键球退出）","查看已完成归档","撤销上一次事项操作"}.Contains(AutomationProperties.GetName(x))).All(b=>{
            Rect bounds=b.TransformToAncestor(window).TransformBounds(new Rect(0,0,b.ActualWidth,b.ActualHeight));return bounds.Left>=0&&bounds.Right<=window.ActualWidth&&bounds.Top>=0&&bounds.Bottom<=window.ActualHeight;
        }),"minimum window keeps primary actions inside bounds");
        double left=window.Left,top=window.Top;
        Click(Named<Button>(window,"收为悬浮球"));Pump(30);
        Check(!window.IsVisible&&window.Bubble.IsVisible&&window.Bubble.Width==68&&window.Bubble.AllowsTransparency,"collapse creates a small transparent floating ball");
        Check(window.Bubble.Topmost&&(GetWindowLong(new WindowInteropHelper(window.Bubble).Handle,-20)&8)!=0,"bubble remains natively topmost");
        Check((GetWindowLong(new WindowInteropHelper(window.Bubble).Handle,-16)&0x20000)==0,"floating ball also excludes shell minimize-all");
        Check(store.Load().IsBubble&&store.Load().Width==560&&store.Load().Height==460,"bubble mode never overwrites expanded dimensions");
        window.BringBack();Pump(30);Check(window.IsVisible&&!window.Bubble.IsVisible&&window.Width==560&&window.Left==left&&window.Top==top,"expand restores exact main window geometry");
        window.CollapseToBubble();window.Bubble.Close();Pump(50);Check(window.IsVisible&&!window.Bubble.IsVisible,"closing bubble restores main window instead of orphaning app");
        Click(Named<Button>(window,"收为悬浮球（右键球退出）"));Pump(30);
        Check(!window.IsVisible&&window.Bubble.IsVisible,"top-right X collapses to bubble without exiting");
        window.BringBack();window.Close();Pump(30);
        Check(!window.IsVisible&&window.Bubble.IsVisible,"system close also collapses to bubble");
        bool didClose=false;window.Closed+=delegate { didClose=true; };
        var exitMenu=Elements<Border>(window.Bubble).First(b=>b.ContextMenu!=null).ContextMenu.Items.OfType<MenuItem>().Single(m=>(string)m.Header=="退出软件");
        exitMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Pump(30);
        Check(didClose&&!window.Bubble.IsVisible,"bubble right-click Exit closes both windows and saves");
        var reopened=new NotesWindow(new NoteStore(store.DirectoryPath),null);reopened.Show();Pump(50);
        Check(!reopened.IsVisible&&reopened.Bubble!=null&&reopened.Bubble.IsVisible,"restart remembers collapsed mode");
        reopened.BringBack();Pump(30);Check(Named<TextBox>(reopened,"象限4新增事项").Text=="保留未提交草稿"&&store.Load().Archive.Count==2,"restart retains draft and all archive entries");
        Click(Named<Button>(reopened,"最小化"));Check(reopened.WindowState==WindowState.Minimized,"minimize still works");reopened.BringBack();
        Pump(30);Check((GetWindowLong(new WindowInteropHelper(reopened).Handle,-16)&0x20000)==0,"desktop policy survives explicit minimize and restore");
        reopened.ExitApp();app.Shutdown();Console.WriteLine(checks+" v2 checks passed.");
    }
}
