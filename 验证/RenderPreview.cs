using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuadrantNotes;

class RenderPreview
{
    [STAThread]
    static void Main(string[] args)
    {
        Application application = new Application();
        string mode=args.Length>5?args[5]:"main";
        string data=Path.Combine(args[0],"render-"+Guid.NewGuid().ToString("N"));
        var store=new NoteStore(data);
        if(mode=="archive") {
            var state=NoteState.CreateDefault();
            for(int i=0;i<4;i++) {
                var task=state.Quadrants[i].Items[0];state.Quadrants[i].Items.RemoveAt(0);
                state.Archive.Add(new CompletedItem { Id=task.Id,Text=task.Text,QuadrantIndex=i,QuadrantTitle=Labels.Titles[i],CompletedAt=DateTimeOffset.Now.AddDays(i<2?0:-1).AddMinutes(-i*15).ToString("o") });
            }
            store.Save(state);
        }
        var window = new NotesWindow(store, null);
        if(mode=="archive")window.ShowArchive(true);
        FrameworkElement root = (FrameworkElement)window.Content;
        if(mode=="bubble") { var bubble=new BubbleWindow(delegate{},delegate{},delegate(double x,double y){});bubble.SetCount(8);root=(FrameworkElement)bubble.Content; }
        double width = double.Parse(args[1]);
        double height = double.Parse(args[2]);
        double scale = double.Parse(args[3]);
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
        RenderTargetBitmap image = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        image.Render(root);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (FileStream output = File.Create(args[4])) encoder.Save(output);
        Console.WriteLine("Rendered " + width + "x" + height + " at " + scale + " scale");
    }
}
