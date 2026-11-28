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
            // Round 483: the call stack of each managed allocation, so the rows name the line that allocates, not only the script.
            // Opt-in (round 511): the stacks cost up to 234 ms in a frame of many allocations, and they spoiled the worst frames.
            if (System.Environment.GetEnvironmentVariable("GB_FIGHT_GC_STACKS") == "1") ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.GCAlloc;
            ProfilerDriver.enabled = true;
        }

        public static string End(string label)
        {
            ProfilerDriver.enabled = false;
            ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.None;
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            var total = new Dictionary<string, double>();
            var self = new Dictionary<string, double>();
            var calls = new Dictionary<string, double>();
            var gc = new Dictionary<string, double>(); // round 477: the managed memory a sample allocates (its own, bytes)
            var nullBy = new Dictionary<string, double>(); // the scripts whose GetComponent found nothing (the editor makes an error string)
            var ancestors = new List<int>();
            var byStack = new Dictionary<string, double>(); // round 483: the bytes of each allocating call stack (the top managed frames)
            var callstack = new List<ulong>();
            int frames = 0, worst = -1;
            float worstMs = 0f;
            var children = new List<int>();
            // Round 517 (the H7 spikes): each frame of 100 ms or more, its 8 largest samples by self time with their callers.
            var spikes = new StringBuilder();
            var inFrame = new List<(int id, string name, float self, float total)>();
            for (int f = first; f >= 0 && f <= last; f++)
            {
                using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
                if (view == null || !view.valid) continue;
                frames++;
                if (view.frameTimeMs > worstMs) { worstMs = view.frameTimeMs; worst = f; }
                bool spike = view.frameTimeMs >= 100f;
                inFrame.Clear();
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
                    if (spike) inFrame.Add((id, name, view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime),
                        view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime)));
                    if (name == "GC.Alloc")
                    {
                        int samples = view.GetItemMergedSamplesCount(id);
                        float allBytes = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                        for (int sIdx = 0; sIdx < samples && sIdx < 8; sIdx++)
                        {
                            callstack.Clear();
                            view.GetItemMergedSampleCallstack(id, sIdx, callstack);
                            var frames3 = new List<string>();
                            foreach (ulong addr in callstack)
                            {
                                HierarchyFrameDataView.MethodInfo m = view.ResolveMethodInfo(addr);
                                if (string.IsNullOrEmpty(m.methodName)) continue;
                                string file = string.IsNullOrEmpty(m.sourceFileName) ? "" : System.IO.Path.GetFileName(m.sourceFileName) + ":" + m.sourceFileLine;
                                frames3.Add(file != "" ? $"{m.methodName} ({file})" : m.methodName);
                                if (frames3.Count == 4) break;
                            }
                            string key = frames3.Count > 0 ? string.Join(" <- ", frames3) : "(no stack)";
                            if (frames3.Count == 0)
                            {
                                ancestors.Clear();
                                view.GetItemAncestors(id, ancestors);
                                if (ancestors.Count > 0) key += " under " + view.GetItemName(ancestors[0]);
                            }
                            byStack[key] = (byStack.TryGetValue(key, out double kb) ? kb : 0) + allBytes / System.Math.Max(1, System.Math.Min(samples, 8));
                        }
                    }
                    if (name == "GetComponentNullErrorMessage")
                    {
                        ancestors.Clear();
                        view.GetItemAncestors(id, ancestors);
                        string by = "?";
                        foreach (int a in ancestors) { string an = view.GetItemName(a); if (an.Contains("::") || an.Contains("[Invoke]") || an.Contains("Coroutine")) { by = an; break; } }
                        nullBy[by] = (nullBy.TryGetValue(by, out double nb) ? nb : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls);
                    }
                    total[name] = (total.TryGetValue(name, out double t) ? t : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
                    self[name] = (self.TryGetValue(name, out double s) ? s : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                    calls[name] = (calls.TryGetValue(name, out double n) ? n : 0) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls);
                    float bytes = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                    if (bytes > 0f && name != "GC.Alloc")
                    {
                        // The GC.Alloc children carry the bytes: the parent's own share is its total less its children's.
                        float childBytes = 0f;
                        foreach (int c in children) if (view.GetItemName(c) != "GC.Alloc") childBytes += view.GetItemColumnDataAsFloat(c, HierarchyFrameDataView.columnGcMemory);
                        float own = System.Math.Max(0f, bytes - childBytes);
                        if (own > 0f) gc[name] = (gc.TryGetValue(name, out double g) ? g : 0) + own;
                    }
                }
                if (spike)
                {
                    string tag = label + "_spike_f" + f + "_" + view.frameTimeMs.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "ms";
                    foreach (var it in inFrame.OrderByDescending(x => x.self).Take(8))
                    {
                        ancestors.Clear();
                        view.GetItemAncestors(it.id, ancestors);
                        var path = new List<string>();
                        foreach (int a in ancestors) { path.Add(view.GetItemName(a)); if (path.Count == 6) break; }
                        spikes.Append(tag).Append('\t').Append(it.name).Append(" <- ").Append(string.Join(" <- ", path).Replace('\t', ' ')).Append('\t')
                          .Append(it.self.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                          .Append(it.total.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append("\t0\t1\n");
                    }
                }
            }
            var sb = new StringBuilder();
            if (frames == 0) return sb.Append(label).Append("\tno profiler frames\n").ToString();
            sb.Append(spikes);
            foreach (KeyValuePair<string, double> p in self.OrderByDescending(p => p.Value).Take(40))
                sb.Append(label).Append('\t').Append(p.Key).Append('\t')
                  .Append((p.Value / frames).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append((total[p.Key] / frames).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append((calls[p.Key] / frames).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append(frames).Append('\n');
            // The allocators: the 25 samples with the most managed memory of their own a frame (KB).
            foreach (KeyValuePair<string, double> p in gc.OrderByDescending(p => p.Value).Take(25))
                sb.Append(label).Append("_gc\t").Append(p.Key).Append('\t')
                  .Append((p.Value / frames / 1024.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append("\t0\t0\t")
                  .Append(frames).Append('\n');
            foreach (KeyValuePair<string, double> p in byStack.OrderByDescending(p => p.Value).Take(20))
                sb.Append(label).Append("_gcstack\t").Append(p.Key.Replace('\t', ' ')).Append('\t')
                  .Append((p.Value / frames / 1024.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append("\t0\t0\t")
                  .Append(frames).Append('\n');
            foreach (KeyValuePair<string, double> p in nullBy.OrderByDescending(p => p.Value).Take(12))
                sb.Append(label).Append("_nullget\t").Append(p.Key).Append('\t')
                  .Append((p.Value / frames).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append("\t0\t0\t").Append(frames).Append('\n');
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
                    string nm = view.GetItemName(id);
                    if (nm == "Loading.ReadObject" || nm == "File.Read" || nm == "Loading.LoadFileHeaders")
                    {
                        // Round 511 (the G18 hitch: 209 ms of a load from disk in a fight): who asked for the load.
                        ancestors.Clear();
                        view.GetItemAncestors(id, ancestors);
                        var path = new List<string>();
                        foreach (int a in ancestors) { path.Add(view.GetItemName(a)); if (path.Count == 10) break; }
                        sb.Append(label).Append("_worst_load\t").Append(nm).Append(" <- ").Append(string.Join(" <- ", path).Replace('\t', ' ')).Append('\t')
                          .Append(view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append("\t0\t0\t1\n");
                    }
                    one.Add((nm, view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime),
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
