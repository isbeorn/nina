using System.Text;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Analysis;
using Microsoft.Diagnostics.Tracing.Etlx;
using Microsoft.Diagnostics.Tracing.EventPipe;
using Microsoft.Diagnostics.Tracing.Parsers;
using TraceLog = Microsoft.Diagnostics.Tracing.Etlx.TraceLog;
using Microsoft.Diagnostics.Tracing.Parsers.Clr;

var tracePath = args[0];
var outDir = args[1];
Directory.CreateDirectory(outDir);

var etlx = Path.Combine(outDir, "trace.etlx");
if (!File.Exists(etlx)) {
    TraceLog.CreateFromEventPipeDataFile(tracePath, etlx);
}

using var log = new TraceLog(etlx);
var source = log.Events.GetSource();
source.NeedLoadedDotNetRuntimes();

var samples = new Dictionary<(CallStackIndex stack, int thread, bool managed), int>();
var ticksPerThread = new Dictionary<int, int>();
var allocs = new Dictionary<(CallStackIndex stack, string type, string kind), (long bytes, int count)>();
double firstSample = double.MaxValue, lastSample = 0;
var sampleLog = new List<(double ts, CallStackIndex stack)>();

var sampleParser = new SampleProfilerTraceEventParser(source);
sampleParser.ThreadSample += d => {
    var key = (d.CallStackIndex(), d.ThreadID, d.Type == ClrThreadSampleType.Managed);
    samples[key] = samples.GetValueOrDefault(key) + 1;
    ticksPerThread[d.ThreadID] = ticksPerThread.GetValueOrDefault(d.ThreadID) + 1;
    sampleLog.Add((d.TimeStampRelativeMSec, key.Item1));
    firstSample = Math.Min(firstSample, d.TimeStampRelativeMSec);
    lastSample = Math.Max(lastSample, d.TimeStampRelativeMSec);
};

source.Clr.GCAllocationTick += d => {
    var key = (d.CallStackIndex(), d.TypeName ?? "?", d.AllocationKind.ToString());
    var cur = allocs.GetValueOrDefault(key);
    allocs[key] = (cur.bytes + d.AllocationAmount64, cur.count + 1);
};

var gcTriggers = new Dictionary<(CallStackIndex stack, string reason), int>();
source.Clr.GCTriggered += d => {
    var key = (d.CallStackIndex(), d.Reason.ToString());
    gcTriggers[key] = gcTriggers.GetValueOrDefault(key) + 1;
};

source.Process();

// ---------- stack resolution ----------
var stackCache = new Dictionary<CallStackIndex, string[]>();

string[] Resolve(CallStackIndex idx) {
    if (idx == CallStackIndex.Invalid) {
        return Array.Empty<string>();
    }

    if (stackCache.TryGetValue(idx, out var cached)) {
        return cached;
    }

    var frames = new List<string>();
    for (var cs = log.CallStacks[idx]; cs != null; cs = cs.Caller) {
        var ca = cs.CodeAddress;
        var name = ca.FullMethodName;
        var mod = ca.ModuleName;
        frames.Add(string.IsNullOrEmpty(name) ? $"{mod}!?" : $"{mod}!{name}");
    }

    var arr = frames.ToArray();
    stackCache[idx] = arr;
    return arr;
}

bool IsNina(string frame) => frame.StartsWith("NINA", StringComparison.OrdinalIgnoreCase) || frame.StartsWith("Accord", StringComparison.OrdinalIgnoreCase);

string[] idleMarkers = {
    "WaitForSignal", "Monitor.Wait", "WaitOneNoCheck", "WaitAnyMultiple", "WaitMultiple", "IOCompletionPoller.Poll",
    "Thread.Sleep", "SleepInternal", "GetMessage", "MsgWaitForMultipleObjects", "WaitMessage", "PenThreadWorker",
    "GetQueuedCompletionStatus", "ManualResetEventSlim.Wait", "SemaphoreSlim.Wait", "SpinThenBlockingWait",
    "WaitForMultipleObjects", "WaitForSingleObject", "Socket.Accept", "TimerQueue", "!?", "Missing Symbol",
    "UnsafeNativeMethods.IntGetMessage", "Gen2GcCallback", "WaitAny(", "Thread.Join", "PipeStream", "NamedPipe",
    "Condition.Wait", "LowLevelMonitor", "WaitSubsystem", "Thread.UninterruptibleSleep",
    "MaybeAddWorkingWorker", "LowLevelLock.WaitAndAcquire", "LowLevelSpinWaiter", "WorkerThread.WorkerThreadStart",
    "WaitHandle.WaitOne("
};

bool IsIdleLeaf(string leaf) => idleMarkers.Any(m => leaf.Contains(m, StringComparison.Ordinal));

int ticks = ticksPerThread.Count == 0 ? 1 : ticksPerThread.Values.Max();
double durationMs = Math.Max(1, lastSample - firstSample);
double msPerSample = durationMs / ticks;

// ---------- thread classification ----------
var uiThreads = new HashSet<int>();
foreach (var kv in samples) {
    if (uiThreads.Contains(kv.Key.thread)) {
        continue;
    }

    var fr = Resolve(kv.Key.stack);
    if (fr.Any(f => f.Contains("Dispatcher.PushFrameImpl")) && fr.Any(f => f.Contains("Application.Run"))) {
        uiThreads.Add(kv.Key.thread);
    }
}

// ---------- CPU aggregation ----------
var exclusive = new Dictionary<string, Stat>();
var ninaIncl = new Dictionary<string, Stat>();
var byNinaFrame = new Dictionary<string, Attribution>();
var uiByNinaFrame = new Dictionary<string, Attribution>();
var idleLeafs = new Dictionary<string, int>();
var perThread = new Dictionary<int, Stat>();
long busyManaged = 0, busyExternal = 0, idle = 0, uiBusy = 0, uiTotal = 0;

foreach (var kv in samples) {
    var fr = Resolve(kv.Key.stack);
    if (fr.Length == 0) {
        continue;
    }

    int n = kv.Value;
    bool managed = kv.Key.managed;
    bool isUi = uiThreads.Contains(kv.Key.thread);
    string leaf = fr[0];

    if (isUi) {
        uiTotal += n;
    }

    if (IsIdleLeaf(leaf)) {
        idle += n;
        idleLeafs[leaf] = idleLeafs.GetValueOrDefault(leaf) + n;
        continue;
    }

    if (managed) {
        busyManaged += n;
    } else {
        busyExternal += n;
    }

    if (isUi) {
        uiBusy += n;
    }

    Get(perThread, kv.Key.thread).Add(n, managed, isUi);
    Get(exclusive, leaf).Add(n, managed, isUi);

    var seen = new HashSet<string>();
    string firstNina = null, secondNina = null;
    foreach (var f in fr) {
        if (!IsNina(f)) {
            continue;
        }

        if (firstNina == null) {
            firstNina = f;
        } else if (secondNina == null && f != firstNina) {
            secondNina = f;
        }

        if (seen.Add(f)) {
            Get(ninaIncl, f).Add(n, managed, isUi);
        }
    }

    var key = firstNina ?? "(no NINA frame)";
    GetA(byNinaFrame, key).Add(n, managed, leaf, secondNina);
    if (isUi) {
        GetA(uiByNinaFrame, key).Add(n, managed, leaf, secondNina);
    }
}

string Ms(long n) => (n * msPerSample).ToString("F0").PadLeft(9);

var sb = new StringBuilder();
sb.AppendLine($"trace: {tracePath}");
sb.AppendLine($"sampled span: {durationMs / 1000:F1} s, sample ticks: {ticks}, ms per sample: {msPerSample:F2}, threads sampled: {ticksPerThread.Count}");
sb.AppendLine($"busy managed: {Ms(busyManaged)} ms   busy external (native/IO/lock): {Ms(busyExternal)} ms   idle: {Ms(idle)} ms (thread-time, summed over threads)");
sb.AppendLine($"UI threads: {string.Join(",", uiThreads)}  UI busy: {Ms(uiBusy)} ms of {Ms(uiTotal)} ms ({100.0 * uiBusy / Math.Max(1, uiTotal):F1}%)");
sb.AppendLine($"allocation tick events: {allocs.Values.Sum(v => v.count)}, sampled bytes: {allocs.Values.Sum(v => v.bytes) / 1048576.0:F0} MB");
File.WriteAllText(Path.Combine(outDir, "00_summary.txt"), sb.ToString());
Console.Write(sb.ToString());

void WriteStats(string file, string title, IEnumerable<KeyValuePair<string, Stat>> items, int top) {
    var w = new StringBuilder();
    w.AppendLine(title);
    w.AppendLine("  busy_ms  managed_ms external_ms     ui_ms  frame");
    foreach (var kv in items.OrderByDescending(k => k.Value.Total).Take(top)) {
        w.AppendLine($"{Ms(kv.Value.Total)} {Ms(kv.Value.Managed)}  {Ms(kv.Value.External)} {Ms(kv.Value.Ui)}  {kv.Key}");
    }

    File.WriteAllText(Path.Combine(outDir, file), w.ToString());
}

void WriteAttr(string file, string title, Dictionary<string, Attribution> items, int top) {
    var w = new StringBuilder();
    w.AppendLine(title);
    foreach (var kv in items.OrderByDescending(k => k.Value.Total).Take(top)) {
        w.AppendLine($"{Ms(kv.Value.Total)} ms (managed {Ms(kv.Value.Managed).Trim()}, external {Ms(kv.Value.Total - kv.Value.Managed).Trim()})  {kv.Key}");
        foreach (var c in kv.Value.Callers.OrderByDescending(c => c.Value).Take(3)) {
            w.AppendLine($"        caller {Ms(c.Value)} ms  {c.Key}");
        }

        foreach (var l in kv.Value.Leafs.OrderByDescending(l => l.Value).Take(6)) {
            w.AppendLine($"        leaf   {Ms(l.Value)} ms  {l.Key}");
        }
    }

    File.WriteAllText(Path.Combine(outDir, file), w.ToString());
}

WriteStats("01_cpu_exclusive_all.txt", "Exclusive busy time by leaf frame (all threads)", exclusive, 80);
WriteStats("02_cpu_nina_inclusive.txt", "Inclusive busy time of NINA/Accord methods (all threads, each method counted once per sample)", ninaIncl, 150);
WriteAttr("03_cpu_by_first_nina_frame.txt", "Busy time attributed to the innermost NINA/Accord frame, with what ran beneath it", byNinaFrame, 80);
WriteAttr("04_ui_thread_by_first_nina_frame.txt", "UI thread busy time attributed to the innermost NINA/Accord frame", uiByNinaFrame, 60);

var iw = new StringBuilder();
iw.AppendLine("External leaf frames classified as idle (sanity check)");
foreach (var kv in idleLeafs.OrderByDescending(k => k.Value).Take(40)) {
    iw.AppendLine($"{Ms(kv.Value)} ms  {kv.Key}");
}

iw.AppendLine();
iw.AppendLine("Busy time per thread");
foreach (var kv in perThread.OrderByDescending(k => k.Value.Total).Take(40)) {
    iw.AppendLine($"{Ms(kv.Value.Total)} ms  thread {kv.Key}{(uiThreads.Contains(kv.Key) ? " (UI)" : "")}");
}

File.WriteAllText(Path.Combine(outDir, "05_idle_and_threads.txt"), iw.ToString());

// ---------- top busy stacks ----------
void WriteTopStacks(string file, string title, Func<int, bool> threadFilter, int top, int depth) {
    var agg = new Dictionary<CallStackIndex, long>();
    foreach (var kv in samples) {
        if (!threadFilter(kv.Key.thread)) {
            continue;
        }

        var fr = Resolve(kv.Key.stack);
        if (fr.Length == 0 || IsIdleLeaf(fr[0])) {
            continue;
        }

        agg[kv.Key.stack] = agg.GetValueOrDefault(kv.Key.stack) + kv.Value;
    }

    var w = new StringBuilder();
    w.AppendLine(title);
    foreach (var kv in agg.OrderByDescending(k => k.Value).Take(top)) {
        w.AppendLine($"--- {Ms(kv.Value).Trim()} ms");
        foreach (var f in Resolve(kv.Key).Take(depth)) {
            w.AppendLine("      " + (f.Length > 230 ? f.Substring(0, 230) : f));
        }
    }

    File.WriteAllText(Path.Combine(outDir, file), w.ToString());
}

WriteTopStacks("06_ui_top_stacks.txt", "Top busy stacks on the UI thread (leaf first)", t => uiThreads.Contains(t), 25, 40);
WriteTopStacks("07_worker_top_stacks.txt", "Top busy stacks on non-UI threads (leaf first)", t => !uiThreads.Contains(t), 40, 32);

// ---------- wall-clock stage timeline ----------
var stages = new (string name, string[] any)[] {
    ("exposure+download (CameraVM.Capture)", new[] { "CameraVM+<Capture>" }),
    ("ToImageData", new[] { "ExposureData+<ToImageData>", ".ToImageData(" }),
    ("render Gray16 source (PrepareImage sync part)", new[] { "ImageUtility.CreateSourceFromArray", "BaseImageData.RenderBitmapSource" }),
    ("statistics", new[] { "ImageStatistics.Create" }),
    ("stretch", new[] { "ImageUtility+<>c__DisplayClass16_0" }),
    ("star detection", new[] { "StarDetection+<Detect>" }),
    ("star annotation", new[] { "GetAnnotatedImage", "StarAnnotator" }),
    ("prepare total (render+stretch+detect+collect)", new[] { "ImageControlVM+<PrepareImage>", "ImageControlVM+<ProcessAndUpdateImage>", "ImageControlVM+<ProcessImage>", "ImageUtility+<>c__DisplayClass16_0", "StarDetection+<Detect>" }),
    ("save FITS", new[] { "BaseImageData.SaveFits", "<SaveToDiskAsync>" }),
    ("ImageSaved handlers (all)", new[] { "ImageSaveController+<>c__DisplayClass21_0" }),
    ("image history append", new[] { "ImageHistoryVM.AppendImageProperties" }),
    ("UI thumbnail", new[] { "ThumbnailVM+<>c__DisplayClass7_0" }),
    ("UI render pass", new[] { "MediaContext.RenderMessageHandler" }),
    ("plugin ninaAPI thumbnails", new[] { "ImageWatcher.CacheThumbnail" }),
};
var stageMask = new Dictionary<CallStackIndex, int>();
var stageTimes = stages.Select(_ => new List<double>()).ToArray();
foreach (var s in sampleLog) {
    if (!stageMask.TryGetValue(s.stack, out var mask)) {
        var fr = Resolve(s.stack);
        for (int si = 0; si < stages.Length; si++) {
            if (fr.Any(f => stages[si].any.Any(a => f.Contains(a, StringComparison.Ordinal)))) {
                mask |= 1 << si;
            }
        }

        stageMask[s.stack] = mask;
    }

    for (int si = 0; mask != 0 && si < stages.Length; si++) {
        if ((mask & (1 << si)) != 0) {
            stageTimes[si].Add(s.ts);
        }
    }
}

var sw3 = new StringBuilder();
sw3.AppendLine("Wall-clock stage intervals (a stage is active while any thread has one of its frames on the stack; gaps up to 25 ms merged)");
sw3.AppendLine("stage | intervals | mean ms | median ms | p95 ms | max ms | total s | % of span");
for (int si = 0; si < stages.Length; si++) {
    var ts = stageTimes[si];
    ts.Sort();
    var durations = new List<double>();
    if (ts.Count > 0) {
        double start = ts[0], prev = ts[0];
        foreach (var t in ts) {
            if (t - prev > 25) {
                durations.Add(prev - start + msPerSample);
                start = t;
            }

            prev = t;
        }

        durations.Add(prev - start + msPerSample);
    }

    durations.Sort();
    if (durations.Count == 0) {
        sw3.AppendLine($"{stages[si].name} | 0 | - | - | - | - | 0 | 0");
        continue;
    }

    double total = durations.Sum();
    sw3.AppendLine($"{stages[si].name} | {durations.Count} | {durations.Average():F0} | {durations[durations.Count / 2]:F0} | {durations[(int)(durations.Count * 0.95)]:F0} | {durations[^1]:F0} | {total / 1000:F1} | {100 * total / durationMs:F0}");
}

File.WriteAllText(Path.Combine(outDir, "08_stage_timeline.txt"), sw3.ToString());

var tw = new StringBuilder();
tw.AppendLine("GC trigger stacks (GCTriggered event, leaf first)");
foreach (var kv in gcTriggers.OrderByDescending(k => k.Value).Take(20)) {
    tw.AppendLine($"--- {kv.Value} x reason {kv.Key.reason}");
    foreach (var f in Resolve(kv.Key.stack).Take(28)) {
        tw.AppendLine("      " + (f.Length > 230 ? f.Substring(0, 230) : f));
    }
}

File.WriteAllText(Path.Combine(outDir, "21_gc_triggers.txt"), tw.ToString());

// ---------- allocations ----------
string Mb(long b) => (b / 1048576.0).ToString("F1").PadLeft(10);

var byType = allocs.GroupBy(a => (a.Key.type, a.Key.kind))
    .Select(g => (g.Key.type, g.Key.kind, bytes: g.Sum(x => x.Value.bytes), count: g.Sum(x => x.Value.count)))
    .OrderByDescending(x => x.bytes);
var aw = new StringBuilder();
aw.AppendLine("Sampled allocations by type (AllocationTick: one event per ~100 KB per heap kind; large objects are caught individually)");
aw.AppendLine("        MB     events  kind   type");
foreach (var t in byType.Take(60)) {
    aw.AppendLine($"{Mb(t.bytes)} {t.count,10}  {t.kind,-6} {t.type}");
}

File.WriteAllText(Path.Combine(outDir, "10_alloc_by_type.txt"), aw.ToString());

var allocByNina = new Dictionary<string, AllocAttr>();
foreach (var kv in allocs) {
    var fr = Resolve(kv.Key.stack);
    var first = fr.FirstOrDefault(IsNina) ?? "(no NINA frame)";
    if (!allocByNina.TryGetValue(first, out var a)) {
        allocByNina[first] = a = new AllocAttr();
    }

    a.Bytes += kv.Value.bytes;
    a.Count += kv.Value.count;
    var tk = $"{kv.Key.type} [{kv.Key.kind}]";
    a.Types[tk] = a.Types.GetValueOrDefault(tk) + kv.Value.bytes;
    var leaf = fr.Length > 0 ? fr[0] : "?";
    a.Leafs[leaf] = a.Leafs.GetValueOrDefault(leaf) + kv.Value.bytes;
}

var nw = new StringBuilder();
nw.AppendLine("Sampled allocated bytes attributed to the innermost NINA/Accord frame");
foreach (var kv in allocByNina.OrderByDescending(k => k.Value.Bytes).Take(70)) {
    nw.AppendLine($"{Mb(kv.Value.Bytes)} MB {kv.Value.Count,8} ev  {kv.Key}");
    foreach (var t in kv.Value.Types.OrderByDescending(t => t.Value).Take(4)) {
        nw.AppendLine($"        type {Mb(t.Value)} MB  {t.Key}");
    }

    foreach (var l in kv.Value.Leafs.OrderByDescending(l => l.Value).Take(3)) {
        nw.AppendLine($"        via  {Mb(l.Value)} MB  {l.Key}");
    }
}

File.WriteAllText(Path.Combine(outDir, "11_alloc_by_first_nina_frame.txt"), nw.ToString());

var sw2 = new StringBuilder();
sw2.AppendLine("Top allocation sites with stacks (leaf first, 18 frames)");
foreach (var kv in allocs.OrderByDescending(a => a.Value.bytes).Take(45)) {
    sw2.AppendLine($"--- {Mb(kv.Value.bytes).Trim()} MB in {kv.Value.count} events, {kv.Key.type} [{kv.Key.kind}]");
    foreach (var f in Resolve(kv.Key.stack).Take(18)) {
        sw2.AppendLine("      " + f);
    }
}

File.WriteAllText(Path.Combine(outDir, "12_alloc_top_stacks.txt"), sw2.ToString());

// ---------- GC ----------
var gw = new StringBuilder();
foreach (var p in source.Processes()) {
    var rt = p.LoadedDotNetRuntime();
    if (rt == null) {
        continue;
    }

    var gcs = rt.GC.GCs;
    gw.AppendLine($"process {p.Name} ({p.ProcessID}): {gcs.Count} GCs");
    if (gcs.Count == 0) {
        continue;
    }

    double span = gcs[^1].StartRelativeMSec - gcs[0].StartRelativeMSec;
    gw.AppendLine($"total pause {gcs.Sum(g => g.PauseDurationMSec):F0} ms, max pause {gcs.Max(g => g.PauseDurationMSec):F1} ms, span {span / 1000:F1} s, allocated between GCs {gcs.Sum(g => g.AllocedSinceLastGCMB):F0} MB");
    foreach (var grp in gcs.GroupBy(g => (g.Generation, g.Type)).OrderBy(g => g.Key.Generation)) {
        gw.AppendLine($"  gen{grp.Key.Generation} {grp.Key.Type}: count {grp.Count()}, pause total {grp.Sum(g => g.PauseDurationMSec):F0} ms, mean {grp.Average(g => g.PauseDurationMSec):F1} ms, max {grp.Max(g => g.PauseDurationMSec):F1} ms");
    }

    gw.AppendLine("  by reason:");
    foreach (var grp in gcs.GroupBy(g => (g.Reason, g.Generation)).OrderByDescending(g => g.Count())) {
        gw.AppendLine($"    {grp.Key.Reason} gen{grp.Key.Generation}: {grp.Count()}");
    }

    gw.AppendLine("  per GC: #, startMs, gen, type, reason, pauseMs, durationMs, heapBeforeMB, heapAfterMB, promotedMB, lohAfterMB, allocSinceLastMB");
    foreach (var g in gcs) {
        double loh = double.NaN;
        try {
            loh = g.GenSizeAfterMB(Gens.GenLargeObj);
        } catch {
        }

        gw.AppendLine($"    {g.Number}, {g.StartRelativeMSec:F0}, {g.Generation}, {g.Type}, {g.Reason}, {g.PauseDurationMSec:F1}, {g.DurationMSec:F1}, {g.HeapSizeBeforeMB:F0}, {g.HeapSizeAfterMB:F0}, {g.PromotedMB:F0}, {loh:F0}, {g.AllocedSinceLastGCMB:F0}");
    }
}

File.WriteAllText(Path.Combine(outDir, "20_gc.txt"), gw.ToString());
Console.WriteLine("reports written to " + outDir);

static Stat Get<TKey>(Dictionary<TKey, Stat> d, TKey k) {
    if (!d.TryGetValue(k, out var s)) {
        d[k] = s = new Stat();
    }

    return s;
}

static Attribution GetA(Dictionary<string, Attribution> d, string k) {
    if (!d.TryGetValue(k, out var s)) {
        d[k] = s = new Attribution();
    }

    return s;
}

class Stat {
    public long Managed, External, Ui;

    public long Total => Managed + External;

    public void Add(int n, bool managed, bool ui) {
        if (managed) {
            Managed += n;
        } else {
            External += n;
        }

        if (ui) {
            Ui += n;
        }
    }
}

class Attribution {
    public long Total, Managed;
    public Dictionary<string, long> Leafs = new();
    public Dictionary<string, long> Callers = new();

    public void Add(int n, bool managed, string leaf, string caller) {
        Total += n;
        if (managed) {
            Managed += n;
        }

        Leafs[leaf] = Leafs.GetValueOrDefault(leaf) + n;
        if (caller != null) {
            Callers[caller] = Callers.GetValueOrDefault(caller) + n;
        }
    }
}

class AllocAttr {
    public long Bytes;
    public int Count;
    public Dictionary<string, long> Types = new();
    public Dictionary<string, long> Leafs = new();
}
