using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace QuadrantNotes
{
    public static class Labels
    {
        public static readonly string[] Titles = { "重要且紧急", "重要不紧急", "紧急不重要", "不重要不紧急" };
        public static readonly string[] Strategies = { "立刻做 · Do", "计划做 · Plan", "授权 / 简化做 · Delegate", "尽量不做 · Delete" };
        public static readonly string[] Descriptions = { "优先处理，亲自完成。", "重点投入，为长期留出时间。", "能交出去就交，减少打断。", "果断砍掉，把时间还给自己。" };
        public static readonly string[] Accents = { "#BE5448", "#578064", "#B18335", "#7B7D91" };
        public static readonly string[] Backgrounds = { "#FCF0ED", "#EEF5EF", "#FCF5E7", "#F1F1F6" };
        public static readonly string[] Outlines = { "#EED7D1", "#D9E7DC", "#EDE0C4", "#DFDFE9" };
    }

    public sealed class TaskItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public static TaskItem Create(string text) { return new TaskItem { Id = Guid.NewGuid().ToString("N"), Text = text }; }
    }

    public sealed class CompletedItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public int QuadrantIndex { get; set; }
        public string QuadrantTitle { get; set; }
        public string CompletedAt { get; set; }
        public DateTime LocalTime()
        {
            DateTimeOffset time;
            return DateTimeOffset.TryParse(CompletedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out time) ? time.LocalDateTime : DateTime.MinValue;
        }
    }

    public sealed class Quadrant
    {
        // Legacy fields retain the original v1 text. Display labels are now fixed by Labels.
        public string Title { get; set; }
        public string Strategy { get; set; }
        public string Text { get; set; }
        public List<TaskItem> Items { get; set; }
        public string Draft { get; set; }
    }

    public sealed class NoteState
    {
        public int Version { get; set; }
        public Quadrant[] Quadrants { get; set; }
        public List<CompletedItem> Archive { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool Pinned { get; set; }
        public bool IsBubble { get; set; }
        public bool HasBubblePosition { get; set; }
        public double BubbleLeft { get; set; }
        public double BubbleTop { get; set; }

        public static NoteState CreateDefault()
        {
            string[][] examples = {
                new[] { "到截止时间的任务", "突发问题与危机" }, new[] { "规划、学习与提升", "健身、关系维护与预防" },
                new[] { "临时会议、电话与消息", "别人的急事" }, new[] { "无目的刷手机与闲聊", "无效加班" }
            };
            return new NoteState {
                Version = 2, Left = -100000, Top = -100000, Width = 740, Height = 610, Pinned = true,
                Archive = new List<CompletedItem>(),
                Quadrants = Enumerable.Range(0, 4).Select(i => new Quadrant {
                    Title = Labels.Titles[i], Strategy = Labels.Strategies[i], Text = "", Draft = "", Items = examples[i].Select(TaskItem.Create).ToList()
                }).ToArray()
            };
        }

        public static void Normalize(NoteState state)
        {
            if (state == null || (state.Version != 1 && state.Version != 2) || state.Quadrants == null || state.Quadrants.Length != 4 || state.Quadrants.Any(q => q == null))
                throw new InvalidOperationException("不支持的数据格式");
            bool legacy = state.Version == 1;
            for (int i = 0; i < 4; i++) {
                Quadrant q = state.Quadrants[i];
                if (legacy) {
                    // Keep every user-written nonempty line, except the exact built-in explanation.
                    q.Items = (q.Text ?? "").Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
                        .Select(line => line.Trim()).Where(line => line.Length > 0 && line != Labels.Descriptions[i])
                        .Select(line => line.StartsWith("•") ? line.Substring(1).TrimStart() : line)
                        .Where(line => line.Length > 0).Select(TaskItem.Create).ToList();
                }
                if (q.Items == null || q.Items.Any(item => item == null)) throw new InvalidOperationException("事项列表损坏");
                q.Draft = q.Draft ?? "";
                foreach (TaskItem item in q.Items) { item.Id = string.IsNullOrEmpty(item.Id) ? Guid.NewGuid().ToString("N") : item.Id; item.Text = item.Text ?? ""; }
            }
            if (state.Archive == null) state.Archive = new List<CompletedItem>();
            if (state.Archive.Any(x => x == null || x.QuadrantIndex < 0 || x.QuadrantIndex > 3)) throw new InvalidOperationException("归档数据损坏");
            foreach (CompletedItem item in state.Archive) { item.Id = string.IsNullOrEmpty(item.Id) ? Guid.NewGuid().ToString("N") : item.Id; item.Text = item.Text ?? ""; }
            var ids = state.Quadrants.SelectMany(q => q.Items.Select(x => x.Id)).Concat(state.Archive.Select(x => x.Id)).ToList();
            if (ids.Count != ids.Distinct().Count()) throw new InvalidOperationException("事项标识重复，已保留原始文件");
            if (double.IsNaN(state.Width) || double.IsInfinity(state.Width)) state.Width = 740;
            if (double.IsNaN(state.Height) || double.IsInfinity(state.Height)) state.Height = 610;
            state.Pinned = true;
            state.Version = 2;
        }
    }

    public sealed class NoteStore
    {
        public readonly string DirectoryPath;
        public readonly string FilePath;
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        private bool recoveredFromBackup;
        private string legacyJson;
        public string RecoveryMessage { get; private set; }
        public bool NeedsMigration { get { return legacyJson != null; } }

        public NoteStore(string directory) { DirectoryPath = Path.GetFullPath(directory); FilePath = Path.Combine(DirectoryPath, "notes.json"); }
        public NoteState Load()
        {
            RecoveryMessage = null; recoveredFromBackup = false; legacyJson = null;
            if (!File.Exists(FilePath)) {
                if (File.Exists(FilePath + ".bak")) { RecoveryMessage = "已从备份恢复内容"; recoveredFromBackup = true; return Read(FilePath + ".bak"); }
                return NoteState.CreateDefault();
            }
            try { return Read(FilePath); }
            catch (Exception ex) {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException)) throw;
                string recovery = Path.Combine(DirectoryPath, "notes-unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
                File.Copy(FilePath, recovery, false);
                if (File.Exists(FilePath + ".bak")) { var state = Read(FilePath + ".bak"); RecoveryMessage = "已从备份恢复；原文件已保留"; recoveredFromBackup = true; return state; }
                throw new InvalidDataException("数据文件无法读取，原文件已保留在：\n" + recovery, ex);
            }
        }
        private NoteState Read(string path)
        {
            string raw = File.ReadAllText(path, Encoding.UTF8);
            NoteState state = serializer.Deserialize<NoteState>(raw);
            bool wasLegacy = state != null && state.Version == 1;
            NoteState.Normalize(state);
            if (wasLegacy) legacyJson = raw;
            return state;
        }
        public void Save(NoteState state)
        {
            Directory.CreateDirectory(DirectoryPath);
            if (legacyJson != null) {
                string backup = Path.Combine(DirectoryPath, "notes-v1-before-upgrade-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
                File.WriteAllText(backup, legacyJson, new UTF8Encoding(false));
                legacyJson = null;
            }
            byte[] bytes = new UTF8Encoding(false).GetBytes(serializer.Serialize(state));
            string pending = Path.Combine(DirectoryPath, "notes-" + Guid.NewGuid().ToString("N") + ".tmp");
            try {
                using (FileStream stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(FilePath)) File.Replace(pending, FilePath, recoveredFromBackup ? null : FilePath + ".bak", true);
                else File.Move(pending, FilePath);
                recoveredFromBackup = false;
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }
    }
}
