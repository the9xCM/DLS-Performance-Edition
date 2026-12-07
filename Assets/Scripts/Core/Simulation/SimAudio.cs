using System;

namespace DLS.Core.Simulation
{
	public class SimAudio
	{
		public const int FreqCount = 256;

		public readonly float[] freqsAll = new float[FreqCount];
		readonly double[] targetAmplitudesPerFreq_temp = new double[FreqCount];
		public readonly double[] targetAmplitudesPerFreq = new double[FreqCount];
		readonly float[] perceptualGainCorrection = new float[FreqCount];

		bool hasInputSinceLastInit;
		bool isSmoothing;

		internal double[] CopyRegisteredAmplitudes() => (double[])targetAmplitudesPerFreq_temp.Clone();
		internal bool HasInput => hasInputSinceLastInit;
		internal bool IsSmoothing => isSmoothing;

		public SimAudio()
		{
			for (int i = 0; i < freqsAll.Length; i++)
			{
				freqsAll[i] = CalculateFrequency(i / 3.0);
				float freqT = i / 255f;
				float eased = EaseQuadInOut(freqT);
				perceptualGainCorrection[i] = 2f * (1f - eased) + 0.35f * eased;
			}
		}

		public void InitFrame()
		{
			if (!hasInputSinceLastInit) return;
			hasInputSinceLastInit = false;

			for (int i = 0; i < targetAmplitudesPerFreq_temp.Length; i++)
			{
				targetAmplitudesPerFreq_temp[i] = 0;
			}
		}

		public void RegisterNote(int index, uint volume)
		{
			if (volume == 0) return;

			hasInputSinceLastInit = true;
			float amplitudeT = MathF.Min(volume / 15f, 1f);
			targetAmplitudesPerFreq_temp[index] += amplitudeT * perceptualGainCorrection[index];
		}

		public void NotifyAllNotesRegistered(double deltaTime)
		{
			if (!hasInputSinceLastInit && !isSmoothing) return;

			const float smoothSpeed = 30f;
			double step = Math.Min(1.0, deltaTime * smoothSpeed);
			isSmoothing = false;

			for (int i = 0; i < targetAmplitudesPerFreq.Length; i++)
			{
				double curr = targetAmplitudesPerFreq[i];
				double target = targetAmplitudesPerFreq_temp[i];
				double delta = target - curr;
				double valNew = curr + delta * step;
				double error = Math.Abs(valNew - target);

				if (error <= 0.0001) valNew = target;
				targetAmplitudesPerFreq[i] = valNew;

				isSmoothing |= valNew > 0;
			}
		}

		public void Reset()
		{
			hasInputSinceLastInit = false;
			isSmoothing = false;
			Array.Clear(targetAmplitudesPerFreq_temp, 0, targetAmplitudesPerFreq_temp.Length);
			Array.Clear(targetAmplitudesPerFreq, 0, targetAmplitudesPerFreq.Length);
		}

		public static float CalculateFrequency(double numAboveA0)
		{
			const double A0Frequency = 27.5;
			return (float)(A0Frequency * Math.Pow(1.059463094359, numAboveA0));
		}

		static float EaseQuadInOut(float t)
		{
			if (t < 0f) t = 0f;
			else if (t > 1f) t = 1f;
			return 3f * (t * t) - 2f * (t * t * t);
		}
	}
}
