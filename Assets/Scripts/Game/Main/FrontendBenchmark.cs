using System;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using DLS.Simulation;
using Unity.Profiling;
using UnityEngine;

namespace DLS.Game
{
	internal static class FrontendBenchmark
	{
		internal static int Mode { get; private set; } = -1;
		internal static bool Running => Mode >= 0;
		internal static long WireTicks;
		internal static bool Paused => Mode == 2 || Mode == 6;
		static string output;
		static double started;
		static double keyStart;
		internal static bool ClockKeyHeld => Mode == 9 && Time.realtimeSinceStartupAsDouble - keyStart < 0.25;
		static int initialTicks;
		static int frames = -1;
		static double seconds;
		static bool screenshot;
		static System.Collections.Generic.List<FrameSample> samples;
		static TimeSpan cpuStarted;
		static int collectionsStarted;
		static long allocatedBefore;
		readonly struct FrameSample
		{
			internal readonly double Elapsed, FrameMs, ProjectMs, WorldMs, UiMs, MainMs, WireMs;
			internal readonly int Steps;
			internal readonly long Batches, Draws, RenderNs, Alloc, Ram, Gfx;
			internal FrameSample(double elapsed, int steps, long update, long world, long ui, long main, long alloc)
			{
				Elapsed = elapsed;
				Steps = steps;
				FrameMs = Time.unscaledDeltaTime * 1000;
				ProjectMs = update * ms;
				WorldMs = world * ms;
				UiMs = ui * ms;
				MainMs = main * ms;
				WireMs = WireTicks * ms;
				Batches = Value(batches);
				Draws = Value(drawCalls);
				RenderNs = Value(render);
				Alloc = alloc;
				Ram = Value(memory);
				Gfx = Value(gpuMemory);
			}
		}
		static string metadata;
		static long initialFontBytes;
		static double loadMs;
		static bool complete;
		static ProfilerRecorder batches;
		static ProfilerRecorder drawCalls;
		static ProfilerRecorder render;
				static ProfilerRecorder memory;
		static ProfilerRecorder gpuMemory;
		static readonly double ms = 1000.0 / Stopwatch.Frequency;
		internal static long Stamp => Stopwatch.GetTimestamp();
		internal static void Launch()
		{
			string[] a = Environment.GetCommandLineArgs();
			int i = Array.IndexOf(a, "-dlsFrontendBench");
			if (i < 0) return;
			string project = a[i+1], chip = a[i+2];
			Mode = int.Parse(a[i+3], CultureInfo.InvariantCulture);
			output = Path.GetFullPath(a[i+4]);
			seconds = double.Parse(a[i+5], CultureInfo.InvariantCulture);
			samples = new System.Collections.Generic.List<FrameSample>((int)Math.Min(500000, seconds * 5000 + 1000));
			screenshot = Mode >= 2;
			long load = Stamp;
			Main.CreateOrLoadProject(project, chip);
			loadMs = (Stamp-load) * ms;
			QualitySettings.vSyncCount = 0;
			string rate = Environment.GetEnvironmentVariable("DLS_FRONTEND_BENCH_FPS");
			Application.targetFrameRate = rate == null ? -1 : int.Parse(rate, CultureInfo.InvariantCulture);
			started = keyStart = Time.realtimeSinceStartupAsDouble;
			batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
			drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
			render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread");
			memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
			gpuMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
			metadata = FormattableString.Invariant($"project={project} chip={chip} mode={Mode} seed=21 cpu={SystemInfo.processorType} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} screen={Screen.width}x{Screen.height} load_ms={loadMs:F3}");
		}
		internal static void ConfigureProject(Project project)
		{
			var description = project.description;
			description.Prefs_SimTargetStepsPerSecond = int.MaxValue;
			description.Prefs_SimPaused = Paused;
			project.description = description;
		}

		internal static void Sample(long start, long update, long world, long ui)
		{
			if (!Running || complete) return;
			double now = Time.realtimeSinceStartupAsDouble;
			if (frames < 0)
			{
				if (now - started < 3) return;
				frames = 0;
				initialTicks = Simulator.simulationFrame;
				initialFontBytes = Seb.Vis.Text.Rendering.TextRenderer.UploadedFontBytes;
				started = now;
				using (var process = Process.GetCurrentProcess()) cpuStarted = process.TotalProcessorTime;
				collectionsStarted = GC.CollectionCount(0);
				allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
				return;
			}
			double elapsed = now - started;
			long allocated = GC.GetAllocatedBytesForCurrentThread();
			samples.Add(new FrameSample(elapsed, Simulator.simulationFrame-initialTicks, update, world, ui, Stamp-start, allocated-allocatedBefore));
			allocatedBefore = allocated;
			frames++;
			if (elapsed < seconds) return;
			complete = true;
			double cpuMs;
			using (var process = Process.GetCurrentProcess()) cpuMs = (process.TotalProcessorTime - cpuStarted).TotalMilliseconds;
			int collected = GC.CollectionCount(0)-collectionsStarted;
			long fontBytes = Seb.Vis.Text.Rendering.TextRenderer.UploadedFontBytes-initialFontBytes;
			int steps = samples[frames-1].Steps;
			using (var writer = new StreamWriter(output + ".csv"))
			{
				writer.WriteLine("elapsed,steps,frame_ms,project_ms,world_ms,ui_ms,main_ms,wire_ms,batches,draw_calls,render_ns,gc_bytes,ram_bytes,gfx_bytes");
				foreach (FrameSample f in samples)
					writer.WriteLine(FormattableString.Invariant($"{f.Elapsed:F6},{f.Steps},{f.FrameMs:F4},{f.ProjectMs:F4},{f.WorldMs:F4},{f.UiMs:F4},{f.MainMs:F4},{f.WireMs:F4},{f.Batches},{f.Draws},{f.RenderNs},{f.Alloc},{f.Ram},{f.Gfx}"));
			}
			File.WriteAllText(output + ".txt", metadata + FormattableString.Invariant($" steps={steps} seconds={elapsed:F6} frames={frames} gc0={collected} cpu_ms={cpuMs:F1} target_fps={Application.targetFrameRate} font_upload_bytes={fontBytes}"));
			batches.Dispose();
			drawCalls.Dispose();
			render.Dispose();
			memory.Dispose();
			gpuMemory.Dispose();
			if (screenshot) ScreenCapture.CaptureScreenshot(output + ".png");
			UnityMain.instance.StartCoroutine(Quit());
		}
		static long Value(ProfilerRecorder recorder) => recorder.Valid ? recorder.LastValue : -1;
		static System.Collections.IEnumerator Quit()
		{
			yield return new WaitForSecondsRealtime(0.4f);
			Application.Quit();
		}
	}
}
