using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using MCG_3DPanel.Services.Update;
using MCG_3DPanel.UI;

[assembly: CommandClass(typeof(MCG_3DPanel.Commands.MainCommand))]

namespace MCG_3DPanel.Commands
{
    /// <summary>
    /// Lệnh DUY NHẤT của tool: <c>MCG_3DPanel</c> (kỹ sư 2026-12-23). Người dùng gõ ⇒ mở palette. Nút palette cần chạy như 1 lệnh
    /// (1 bước Undo, AutoCAD tự khoá bản vẽ, hỏi điểm được) ⇒ <see cref="Send"/> xếp việc rồi gọi chính lệnh này.
    /// KHÔNG thêm [CommandMethod] khác.
    /// </summary>
    public class MainCommand
    {
        public const string Name = "MCG_3DPanel";
        private static readonly PaletteQueue Queue = new PaletteQueue();

        [CommandMethod(Name, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.NoHistory)]
        public void Run()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Action work = doc == null ? null : Queue.Take(doc.Database);
            if (work != null) work();
            else PaletteManager.Instance.Show();
        }

        /// <summary>Lý do chưa chạy được (lệnh dở, đang Pick); null = chạy được. Gửi lúc này thì tên lệnh bị gõ vào prompt đang chờ.</summary>
        public static string Refusal(Document doc)
            => Remote3DSession.Busy(doc)
            ?? (CadPick.IsPicking || !doc.Editor.IsQuiescent ? "Finish the selection in the drawing first (Enter = done, Esc = clear)." : null);

        /// <summary>Chạy <paramref name="work"/> trong ngữ cảnh lệnh của <paramref name="doc"/> (đang active).
        /// <paramref name="keepSelection"/> = việc dùng phần đang chọn sẵn; không thì bỏ chọn trước như lệnh thường.</summary>
        public static void Send(Document doc, Action work, bool keepSelection = false)
        {
            Queue.Add(doc.Database, keepSelection ? work : () =>
            {
                doc.Editor.SetImpliedSelection(new ObjectId[0]);
                work();
            });
            doc.SendStringToExecute(Name + " ", true, false, false);
        }

        internal static void ForgetDatabase(Database db) => Queue.Forget(db);
    }
}
