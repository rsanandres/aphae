using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Aphae.SmallTalkTool
{
    /// <summary>
    /// Watches how much memory a model takes while it works, on a Mac. The
    /// model runs in a process that Ollama starts. What macOS counts for that
    /// process (its physical footprint, the number in Activity Monitor) holds
    /// the graphics memory too, which plain ps leaves out. It does not hold
    /// weights that are only mapped in from the file, as one of Ollama's two
    /// runners does, so those are added: they take up memory all the same.
    /// </summary>
    sealed class Memory : IDisposable
    {
        sealed record Sample(double Seconds, int Asked, double PsGb, double FootprintGb, double MappedGb, double PeakGb, double SwapGb);

        [StructLayout(LayoutKind.Sequential)]
        unsafe struct Usage // rusage_info_v4 from sys/resource.h
        {
            public fixed byte Uuid[16];
            public fixed ulong Values[35];
        }

        [DllImport("/usr/lib/libproc.dylib")]
        static extern int proc_pid_rusage(int pid, int flavor, out Usage usage);
        const int FootprintAt = 7, LifetimePeakAt = 28;

        readonly Ollama _ollama;
        readonly string _path;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly List<Sample> _samples = new List<Sample>();
        readonly CancellationTokenSource _stop = new CancellationTokenSource();
        readonly Task _watch;
        /// <summary>Lines asked for so far.</summary>
        public int Asked;

        public Memory(Ollama ollama, string path)
        {
            _ollama = ollama;
            _path = path;
            _watch = Task.Run(Watch);
        }

        async Task Watch()
        {
            while (!_stop.IsCancellationRequested)
            {
                try { _samples.Add(await Take()); }
                catch (Exception e) when (e is System.Net.Http.HttpRequestException || e is InvalidOperationException || e is FormatException) { }
                try { await Task.Delay(5000, _stop.Token); }
                catch (OperationCanceledException) { }
            }
        }

        async Task<Sample> Take()
        {
            double ps = 0;
            foreach (var running in (await _ollama.Get("/api/ps"))["models"]?.AsArray() ?? new JsonArray())
                ps += (double)running["size"] / 1e9;
            double now = 0, mapped = 0, peak = 0;
            foreach (int pid in Runners())
                if (Footprint(pid, out double is_, out double was))
                {
                    now += is_;
                    peak += was;
                    mapped += Mapped(pid);
                }
            return new Sample(_clock.Elapsed.TotalSeconds, Asked, ps, now, mapped, peak, Swap());
        }

        static unsafe bool Footprint(int pid, out double now, out double peak)
        {
            bool ok = proc_pid_rusage(pid, 4, out Usage usage) == 0;
            now = ok ? usage.Values[FootprintAt] / 1e9 : 0;
            peak = ok ? usage.Values[LifetimePeakAt] / 1e9 : 0;
            return ok;
        }

        // What is in memory of the files a process has mapped, as the footprint tool counts it: "0 B    2100 MB    0 B    10    mapped file".
        static double Mapped(int pid)
        {
            foreach (string line in Run("/usr/bin/footprint", pid.ToString()))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 4 && line.TrimEnd().EndsWith(" mapped file", StringComparison.Ordinal))
                    return double.Parse(parts[2], CultureInfo.InvariantCulture) * (parts[3] switch { "GB" => 1073741824d, "MB" => 1048576d, "KB" => 1024d, _ => 1d }) / 1e9;
            }
            return 0;
        }

        // Every process "ollama serve" has started.
        static IEnumerable<int> Runners() =>
            Run("/usr/bin/pgrep", "-f", "ollama serve").SelectMany(serve => Run("/usr/bin/pgrep", "-P", serve)).Select(int.Parse);

        /// <summary>Swap in use on the whole Mac, in GB.</summary>
        public static double Swap()
        {
            string text = string.Join(" ", Run("/usr/sbin/sysctl", "-n", "vm.swapusage")); // "total = 5120.00M  used = 3577.00M  free = ..."
            int at = text.IndexOf("used = ", StringComparison.Ordinal);
            return at < 0 ? 0 : double.Parse(text.Substring(at + 7, text.IndexOf('M', at) - at - 7), CultureInfo.InvariantCulture) * 1048576 / 1e9;
        }

        static string[] Run(string program, params string[] args)
        {
            var start = new ProcessStartInfo(program) { RedirectStandardOutput = true };
            foreach (string arg in args)
                start.ArgumentList.Add(arg);
            using var process = Process.Start(start);
            string said = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return said.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Stop watching, half a minute after the last line so that the level it settles at shows, and say what was seen.</summary>
        public async Task Finish(double swapBefore)
        {
            double last = _clock.Elapsed.TotalSeconds;
            await Task.Delay(30000);
            _stop.Cancel();
            await _watch;
            File.WriteAllLines(_path, _samples.Select(s => FormattableString.Invariant($"{s.Seconds:0},{s.Asked},{s.PsGb:0.00},{s.FootprintGb:0.00},{s.MappedGb:0.00},{s.PeakGb:0.00},{s.SwapGb:0.00}")).Prepend("seconds,asked,ollama_ps_gb,footprint_gb,mapped_weights_gb,footprint_peak_gb,swap_gb"));
            var settled = _samples.Where(s => s.Seconds > last + 5).ToList();
            double Middle(Func<Sample, double> of) => settled.Select(of).OrderBy(x => x).ElementAt(settled.Count / 2);
            Console.WriteLine($"memory after {Asked} lines asked for: ollama ps settles at {Middle(s => s.PsGb):0.0} GB, peak {_samples.Max(s => s.PsGb):0.0} GB; " +
                $"the process settles at {Middle(s => s.FootprintGb + s.MappedGb):0.0} GB, peak {_samples.Max(s => s.PeakGb) + _samples.Max(s => s.MappedGb):0.0} GB (of it weights mapped from the file {_samples.Max(s => s.MappedGb):0.0} GB); " +
                $"swap before loading {swapBefore:0.0} GB, highest {_samples.Max(s => s.SwapGb):0.0} GB, at the end {_samples[^1].SwapGb:0.0} GB");
        }

        public void Dispose() => _stop.Dispose();
    }
}
