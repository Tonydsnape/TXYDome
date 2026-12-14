#if UNITY_EDITOR || DEV_TOOLS_PROBE
using System;
using System.Linq;
using TXYDome.FrameTrace;
using TXYDome.SurveyWorkload;
using TXYDome.SymbolTiming;
using UnityEngine;

namespace TXYDome.DevTools
{
    public static class ToolEvidence
    {
        public static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException(detail);
        }

        static Difference Expect(TraceDiff diff, int f, Stage stage, Signal field)
        {
            var actual = diff.First;
            Require(actual.HasValue && actual.Value.Frame == f && actual.Value.Stage == stage &&
                    actual.Value.Field == field && actual.Value.A != actual.Value.B, $"Expected F{f}/{stage}/{field}.");
            return actual.Value;
        }
        public static void Trace(FrameTraceLab lab)
        {
            lab.Record(Drift.None, lab.FaultFrame);
            Require(!lab.Diff.First.HasValue && lab.Diff.DifferentRows == 0, "Clean replay reported a split.");
            foreach (int f in new[] { 1, lab.FaultFrame, FrameTraceLab.Frames })
            {
                lab.Record(Drift.Trim, f);
                var d = Expect(lab.Diff, f, Stage.TrimSail, Signal.Thrust);
                Require(d.A == 4 + lab.A[f, Stage.ReadHelm].Input && d.B == d.A + 1, "Wrong reported thrust values.");
                Require(!lab.Diff.Changed(f, Stage.ReadHelm) && lab.Diff.Changed(f, Stage.Advance) &&
                        lab.B[f, Stage.Advance].Ship.Distance == lab.A[f, Stage.Advance].Ship.Distance + 1 &&
                        lab.Diff.Changed(FrameTraceLab.Frames, Stage.Quench), "Missed propagation to distance.");
                lab.Select(FrameTraceLab.Frames, Stage.Quench); lab.Jump();
                Require(lab.Frame == f && lab.Step == Stage.TrimSail, "First split seek failed.");
                Debug.Log($"[FRAME TRACE] first F{f}/{d.Stage}/{d.Field}: A={d.A} B={d.B}; {lab.Diff.DifferentRows} unequal rows.");
            }
            lab.Record(Drift.Flash, 29);
            var pulse = Expect(lab.Diff, 29, Stage.Flash, Signal.Lamp);
            Require(lab.Diff.DifferentRows == 1 && !lab.Diff.Changed(29, Stage.Quench) &&
                    !lab.Diff.FrameChanged(FrameTraceLab.Frames), "One-stage glitch did not reconverge.");

            // 两端都不开故障，只改一条真实输入。诊断器仍应指出 Input，而不是预设里的任一故障点。
            int[] tape = VoyageTrace.MakeTape(75, 12);
            var left = new VoyageTrace(75, tape, Drift.None, 1);
            tape[5]++;
            var right = new VoyageTrace(75, tape, Drift.None, 1);
            var input = Expect(new TraceDiff(left, right), 6, Stage.ReadHelm, Signal.Input);
            Require(input.B == tape[5] && input.A == tape[5] - 1, "Captured input mutated after recording.");
            Debug.Log($"[FRAME TRACE] PASS | clean 0/240; F29/Flash/Lamp A={pulse.A} B={pulse.B}, only 1/240 rows, equal at Quench; input-only F6.");
        }

        public static void Timing(SymbolTimingLab lab)
        {
            foreach (bool terrain in new[] { true, false })
            {
                lab.Record(terrain);
                var batch = lab.Batch; var rows = batch.Ranking;
                string hot = terrain ? nameof(SurveyKernels.ScanRidges) : nameof(SurveyKernels.DecodeBeacons);
                Require(rows[0].Name == nameof(SurveyKernels) + "." + hot, "Unexpected measured hotspot: " + rows[0].Name);
                Require(rows.All(m => m.Calls == SurveyBatch.Pings) && batch.Digest == batch.PlainDigest,
                        "Sample counts or uninstrumented digest differ.");
                Debug.Log($"[SYMBOL TIMING] {(terrain ? "terrain" : "beacons")} {batch.Digest:X8}: " +
                          string.Join("; ", rows.Select(m => $"{m.Name} {m.Calls} calls {m.Milliseconds:F4} ms")));
            }
            // 摘要外再逐项检查每个新包装器：零、小批、较大批；还要验证测量一次恰好计一次。
            foreach (var m in SurveyBindings.Create())
            {
                int n = 0;
                foreach (int size in new[] { 0, 1, 237 })
                {
                    var ping = new SurveyPing(47, size, size);
                    Require(m.Invoke(ping) == m.Plain(ping) && m.Calls == ++n, "Wrapper changed value or count: " + m.Name);
                }
            }
            Debug.Log("[SYMBOL TIMING] PASS | switch changed top symbol, counts reset, measured and direct values match.");
        }
    }
}
#endif
