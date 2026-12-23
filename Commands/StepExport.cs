using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using MCG_3DPanel.Services;

namespace MCG_3DPanel.Commands
{
    /// <summary>
    /// Export STEP (tab Result, spec 2026-11-04 §15) qua lệnh STEPOUT của AutoCAD Mechanical (Acadm/atf_step_out.arx).
    /// Kiểm trực tiếp 2026-12-22 (AutoCAD Mechanical 2026): STEPOUT không hỏi chọn đối tượng — xuất MỌI solid của bản vẽ, kể cả solid trong
    /// block — và luôn mở hộp thoại lưu file, kể cả khi FILEDIA=0; không có cách gọi không hộp thoại. Vì vậy không truyền tên file, không
    /// explode bản sao: file 3D mỗi panel 1 file nên STEP của bản vẽ chính là STEP của panel.
    /// </summary>
    public class StepExport
    {
        private const string LOG = "[StepExport]";

        /// <summary>Báo tab Result kết quả (thông điệp, lỗi?). Mọi lối ra của lệnh đều phải báo (trạng thái không được treo).</summary>
        public static event System.Action<string, bool> Finished;

        /// <summary>Có lệnh STEPOUT không (chỉ khi chạy profile AutoCAD Mechanical).</summary>
        public static bool IsAvailable()
        {
            // CommandTypeFlags 0 = tên lệnh chưa được đăng ký.
            try { return (int)Autodesk.AutoCAD.Internal.Utils.IsCommandNameInUse("STEPOUT") != 0; }
            catch { return false; }
        }

        /// <summary>Gọi từ Palette: kiểm rồi chạy qua lệnh MCG_3DPanel (cần command context cho ed.Command).</summary>
        public static void Request(IEnumerable<BuildResult> builds)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) { Finished?.Invoke("No drawing is open.", true); return; }
            // Bản 2D: panel chỉ đọc nền từ file 3D, trong bản vẽ này không có solid nào để xuất.
            if (!builds.Any(b => b.Kept && !b.BlockRefId.IsNull && b.BlockRefId.Database == doc.Database))
            {
                Finished?.Invoke("The solids are in the 3D file — open <panel>_3D.dwg, then export STEP.", true);
                return;
            }
            string busy = MainCommand.Refusal(doc);
            if (busy != null) { Finished?.Invoke(busy, true); return; }
            MainCommand.Send(doc, Export);
        }

        private static void Export()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            string message;
            bool error = false;
            try
            {
                // Tên STEPOUT đề nghị: <bản vẽ>.stp cạnh bản vẽ. Người dùng đổi tên / bấm Cancel thì lệnh không cho biết ⇒ nói đúng như vậy.
                string proposed = Path.ChangeExtension(doc.Name, ".stp");
                DateTime start = DateTime.UtcNow.AddSeconds(-2);
                doc.Editor.Command("_.STEPOUT");
                bool written = File.Exists(proposed) && File.GetLastWriteTimeUtc(proposed) >= start;
                message = written ? $"Exported {proposed}"
                                  : "STEP export closed. If you pressed Save, the STEP file is in the folder you chose in the dialog; Cancel writes no file.";
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\n{LOG} {ex}\n");
                message = "The STEP export failed: " + ex.Message;
                error = true;
            }
            Finished?.Invoke(message, error);
        }
    }
}
