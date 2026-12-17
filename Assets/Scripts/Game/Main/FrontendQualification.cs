using System;
using System.IO;
using DLS.Description;
using DLS.Simulation;
using UnityEngine;

namespace DLS.Game
{
	internal static class FrontendQualification
	{
		internal static bool TryLaunch()
		{
			string[] args = Environment.GetCommandLineArgs();
			int command = Array.IndexOf(args, "-dlsFrontendQualify");
			bool kernel = command < 0;
			if (kernel) command = Array.IndexOf(args, "-dlsFrontendKernel");
			if (command < 0) return false;
			try
			{
				Main.CreateOrLoadProject(args[command + 1], args[command + 2]);
				Project project = Main.ActiveProject;
				project.NotifyExit();
				DevChipInstance chip = project.ViewedChip;
				UnityNativeSimBridge.InitializeFromLiveDevChip(chip, project.chipLibrary,
					project.rootSimChip, project.stepsPerClockTransition, 21);
				Simulator.stepsPerClockTransition = project.stepsPerClockTransition;
				if (kernel)
				{
					int steps = int.Parse(args[command + 4]);
					int batch = int.Parse(args[command + 5]);
					string output = args[command + 3];
					File.WriteAllText(output + ".root.json", DLS.SaveSystem.Saver.CreateSerializedChipDescription(
						DLS.SaveSystem.DescriptionCreator.CreateChipDescription(chip)));
					File.WriteAllText(output, UnityNativeSimBridge.MeasureDiagnosticKernel(steps, batch));
					File.WriteAllText(output + ".state.json", Newtonsoft.Json.JsonConvert.SerializeObject(
						UnityNativeSimBridge.CaptureDiagnosticSnapshot()));
					UnityNativeSimBridge.DisposeInstance();
					Application.Quit(0);
					return true;
				}

				var extra = new DevPinInstance(new PinDescription
				{
					Name = "Frontend qualification input",
					ID = 1836001,
					BitCount = PinBitCount.Bit1
				}, true);
				using var writer = new StreamWriter(args[command + 3]);
				CheckRateAccounting();
				for (int step = 0; step < 4096; step++)
				{
					if (step == 1024) chip.AddNewDevPin(extra, false);
					if (step == 3072) chip.DeleteDevPin(extra);
					Simulator.ApplyModifications();
					var inputs = chip.GetInputPins();
					// Hold values across many steps, then change one root pin.
					if ((step & 31) == 0 && inputs.Length != 0)
					{
						var pin = inputs[(step / 32) % inputs.Length];
						pin.Pin.PlayerInputState = (step & 127) < 64 ? 0u : 1u;
					}
					if ((step & 127) == 64)
						UnityNativeSimBridge.SetDiagnosticKeyboardMask(1UL << ('C' - 'A'));
					if ((step & 127) == 96)
						UnityNativeSimBridge.SetDiagnosticKeyboardMask(0);
					int completed = UnityNativeSimBridge.StepSimulation(project.rootSimChip, inputs, project.audioState.simAudio);
					if (completed != 1) throw new InvalidOperationException($"Step {step} returned {completed}");
					if ((step & 31) == 0 || step == 4095)
					{
						UnityNativeSimBridge.SyncVisualStateToSimChip(project.rootSimChip);
						var state = UnityNativeSimBridge.CaptureDiagnosticSnapshot();
						if ((step & 127) != 0 && step != 4095)
						{
							writer.WriteLine(FormattableString.Invariant($"{step},{state.SimulationFrame},{state.ComputeObservableDigest():X16}"));
							continue;
						}
						string serialized = Newtonsoft.Json.JsonConvert.SerializeObject(state);
						using var sha = System.Security.Cryptography.SHA256.Create();
						byte[] digest = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(serialized));
						writer.WriteLine(FormattableString.Invariant($"{step},{state.SimulationFrame},{BitConverter.ToString(digest).Replace("-", string.Empty)}"));
					}
				}

				UnityNativeSimBridge.DisposeInstance();
				Application.Quit(0);
				return true;
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogException(ex);
				Application.Quit(1);
				return true;
			}
		}

		static void CheckRateAccounting()
		{
			const int window = 1500;
			var random = new System.Random(21);
			var baseline = new System.Collections.Generic.Queue<long>();
			var candidate = new SimulationRateWindow(window);
			double expected = 0, actual = 0;
			long time = 0;
			for (int i = 0; i < 100000; i++)
			{
				if ((i & 4095) == 0) time += 1600;
				else if ((i & 15) == 0) time += random.Next(12);
				bool complete = random.Next(4) != 0;
				if (complete) baseline.Enqueue(time);
				while (baseline.Count > 0 && time - baseline.Peek() > window) baseline.Dequeue();
				if (baseline.Count == 0) expected = 0;
				else if (time > baseline.Peek()) expected = baseline.Count / (double)(time - baseline.Peek()) * 1000;
				actual = candidate.Add(time, complete, actual);
				if (actual != expected) throw new InvalidOperationException($"Rate accounting at sample {i}");
			}
		}
	}
}
