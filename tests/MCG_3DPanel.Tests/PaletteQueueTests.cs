using System;
using MCG_3DPanel.Services.Update;
using Xunit;

namespace MCG_3DPanel.Tests
{
    public class PaletteQueueTests
    {
        [Fact]
        public void Take_NothingQueued_ReturnsNull_SoTheCommandOpensThePalette()
            => Assert.Null(new PaletteQueue().Take("A"));

        [Fact]
        public void Take_GivesEachJobOnce_InClickOrder()
        {
            var q = new PaletteQueue();
            Action one = () => { }, two = () => { throw new Exception(); };
            q.Add("A", one);
            q.Add("A", two);
            Assert.Same(one, q.Take("A"));
            Assert.Same(two, q.Take("A"));
            Assert.Null(q.Take("A"));
        }

        [Fact]
        public void Take_NeverRunsAJobOfAnotherDrawing()
        {
            var q = new PaletteQueue();
            Action job = () => { };
            q.Add("A", job);
            Assert.Null(q.Take("B"));
            Assert.Same(job, q.Take("A"));
        }

        [Fact]
        public void Forget_ClosedDrawing_DropsOnlyItsJobs()
        {
            var q = new PaletteQueue();
            Action b = () => { };
            q.Add("A", () => { });
            q.Add("B", b);
            q.Forget("A");
            Assert.Null(q.Take("A"));
            Assert.Same(b, q.Take("B"));
        }
    }
}
