#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;

namespace GlorifiedBody.Editor.Automation
{
    /// <summary>
    /// The profiler breakdown of the fight test (round 472, FightPerfPlaythrough calls it by reflection in an editor play run). Begin
    /// clears the frames and starts the profiler. End stops it and gives the samples of the frames it holds, merged by name: the mean
    /// total and self time of each sample for each frame, the 40 largest by self time (a script's Update, the physics, the animation).
    /// </summary>
    public static class FightProfile
    {
        public static void Begin()
        {
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.enabled = true;
        }

        public static string End(string label)
        {
            ProfilerDriver.enabled = false;
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            var total = new Dictionary<string, double>();
            var self = new Dictionary<string, double>();
            var calls = new Dictionary<string, double>();
            int frames = 0, worst = -1;
            float worstMs = 0f;
            var children = new List<int>();
            for (int f = first; f >= 0 && f <= last; f++)
            {
                using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
                if (view == null || !view.valid) continue;
                frames++;
                if (view.frameTimeMs > worstMs) { worstMs = view.frameTimeMs; worst = f; }
                var stack = new Stack<int>();
                stack.Push(view.GetRootItemID());
                while (stack.Count > 0)
                {
                    int id = stack.Pop();
                    children.Clear();
                    view.GetItemChildren(id, children);
                    foreach (int c in children) stack.Push(c);
                    if (id == view.GetRootItemID()) continue;
                    string name = view.GetItemName(id);
                    total[name] = (total.TryGetValue(name, out double t) ? t : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
                    self[name] = (self.TryGetValue(name, out double s) ? s : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                    calls[name] = (calls.TryGetValue(name, out double n) ? n : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls);
                }
            }
            var sb = new StringBuilder();
            if (frames == 0) return sb.Append(label).Append("\tno profiler frames\n").ToString();
            foreach (KeyValuePair<string, double> p in self.OrderByDescending(p => p.Value).Take(40))
                sb.Append(label).Append('\t').Append(p.Key).Append('\t')
                  .Append((p.Value / frames).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append((total[p.Key] / frames).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append((calls[p.Key] / frames).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append(frames).Append('\n');
            // The worst frame alone (round 474, the hitch when the soldiers first see her): its largest samples by self time.
            if (worst >= 0)
            {
                using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(worst, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
                var one = new List<(string name, float self, float total, float calls)>();
                var stack = new Stack<int>();
                stack.Push(view.GetRootItemID());
                while (stack.Count > 0)
                {
                    int id = stack.Pop();
                    children.Clear();
                    view.GetItemChildren(id, children);
                    foreach (int c in children) stack.Push(c);
                    if (id == view.GetRootItemID()) continue;
                    one.Add((view.GetItemName(id), view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime),
                        view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime), view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls)));
                }
                foreach (var s in one.OrderByDescending(s => s.self).Take(30))
                    sb.Append(label).Append("_worst_").Append(worstMs.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append("ms\t").Append(s.name).Append('\t')
                      .Append(s.self.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                      .Append(s.total.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                      .Append(s.calls.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append("\t1\n");
            }
            return sb.ToString();
        }
    }
}
#endif
