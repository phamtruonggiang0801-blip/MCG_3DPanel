using System;
using System.Collections.Generic;

namespace MCG_3DPanel.Services.Update
{
    /// <summary>Việc nút palette nhờ lệnh MCG_3DPanel chạy, theo từng bản vẽ. Mỗi lần gửi lệnh lấy đúng 1 việc của bản vẽ đó, theo thứ tự
    /// bấm; bản vẽ không có việc nào ⇒ null (người dùng tự gõ lệnh ⇒ mở palette).</summary>
    public sealed class PaletteQueue
    {
        private readonly List<(object Drawing, Action Work)> _items = new List<(object, Action)>();

        public void Add(object drawing, Action work) => _items.Add((drawing, work));

        public Action Take(object drawing)
        {
            int i = _items.FindIndex(x => Equals(x.Drawing, drawing));
            if (i < 0) return null;
            Action work = _items[i].Work;
            _items.RemoveAt(i);
            return work;
        }

        /// <summary>Bản vẽ đóng ⇒ bỏ việc còn treo của nó.</summary>
        public void Forget(object drawing) => _items.RemoveAll(x => Equals(x.Drawing, drawing));
    }
}
