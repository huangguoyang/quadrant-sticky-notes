using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace QuadrantNotes
{
    public static class ClipboardEditing
    {
        public static void Attach(TextBox box)
        {
            box.CommandBindings.Add(new CommandBinding(ApplicationCommands.Paste,
                delegate(object sender, ExecutedRoutedEventArgs e) { Paste(box); e.Handled=true; },
                delegate(object sender, CanExecuteRoutedEventArgs e) { e.CanExecute=!box.IsReadOnly; e.Handled=true; }));
            box.CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy,
                delegate(object sender, ExecutedRoutedEventArgs e) { Copy(box,false); e.Handled=true; },
                delegate(object sender, CanExecuteRoutedEventArgs e) { e.CanExecute=box.SelectionLength>0; e.Handled=true; }));
            box.CommandBindings.Add(new CommandBinding(ApplicationCommands.Cut,
                delegate(object sender, ExecutedRoutedEventArgs e) { Copy(box,true); e.Handled=true; },
                delegate(object sender, CanExecuteRoutedEventArgs e) { e.CanExecute=!box.IsReadOnly&&box.SelectionLength>0; e.Handled=true; }));
            box.InputBindings.Add(new KeyBinding(ApplicationCommands.Paste, Key.V, ModifierKeys.Control) { CommandTarget=box });
            box.InputBindings.Add(new KeyBinding(ApplicationCommands.Copy, Key.C, ModifierKeys.Control) { CommandTarget=box });
            box.InputBindings.Add(new KeyBinding(ApplicationCommands.Cut, Key.X, ModifierKeys.Control) { CommandTarget=box });
            box.InputBindings.Add(new KeyBinding(ApplicationCommands.Paste, Key.Insert, ModifierKeys.Shift) { CommandTarget=box });
            box.InputBindings.Add(new KeyBinding(ApplicationCommands.Copy, Key.Insert, ModifierKeys.Control) { CommandTarget=box });
            var menu=new ContextMenu();
            menu.Items.Add(new MenuItem { Header="撤销",Command=ApplicationCommands.Undo,CommandTarget=box,InputGestureText="Ctrl+Z" });
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header="剪切",Command=ApplicationCommands.Cut,CommandTarget=box,InputGestureText="Ctrl+X" });
            menu.Items.Add(new MenuItem { Header="复制",Command=ApplicationCommands.Copy,CommandTarget=box,InputGestureText="Ctrl+C" });
            menu.Items.Add(new MenuItem { Header="粘贴",Command=ApplicationCommands.Paste,CommandTarget=box,InputGestureText="Ctrl+V" });
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header="全选",Command=ApplicationCommands.SelectAll,CommandTarget=box,InputGestureText="Ctrl+A" });
            box.ContextMenu=menu;
            box.PreviewMouseRightButtonDown+=delegate { box.Focus(); };
        }
        private static bool Retry(Action operation)
        {
            for(int attempt=0;attempt<6;attempt++) {
                try { operation();return true; }
                catch(ExternalException) { if(attempt<5)Thread.Sleep(20); }
            }
            return false;
        }
        private static void Notice(TextBox box,string message)
        {
            var tip=new ToolTip { Content=message,PlacementTarget=box,IsOpen=true };
            var timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(3) };
            timer.Tick+=delegate { timer.Stop();tip.IsOpen=false; };timer.Start();
        }
        private static void Paste(TextBox box)
        {
            string text=null;
            if(!Retry(delegate {
                if(Clipboard.ContainsText(TextDataFormat.UnicodeText))text=Clipboard.GetText(TextDataFormat.UnicodeText);
                else if(Clipboard.ContainsText(TextDataFormat.Text))text=Clipboard.GetText(TextDataFormat.Text);
            })) { Notice(box,"剪贴板暂时被占用，请稍后再试。");return; }
            if(string.IsNullOrEmpty(text)) { Notice(box,"剪贴板中没有可粘贴的文字。");return; }
            PasteText(box,text);
        }
        public static void PasteText(TextBox box,string text)
        {
            if(box.IsReadOnly || text==null)return;
            // Preserve pasted lines in the compact add editor; AddDraft splits them on Enter.
            box.Focus();int start=box.SelectionStart;
            box.BeginChange();try { box.SelectedText=text;box.Select(start+text.Length,0); } finally { box.EndChange(); }
            box.ScrollToEnd();
        }
        private static void Copy(TextBox box,bool cut)
        {
            string selection=box.SelectedText;if(selection.Length==0)return;
            if(!Retry(delegate { Clipboard.SetText(selection,TextDataFormat.UnicodeText); })) { Notice(box,"剪贴板暂时被占用，请稍后再试。");return; }
            if(cut&&!box.IsReadOnly)box.SelectedText="";
        }
    }
}
