using System.Collections.Generic;

namespace DLS.Game
{
	internal sealed class SimulationRateWindow
	{
		readonly Queue<(long Millisecond, int Count)> completedBuckets;
		readonly int windowMs;
		long currentMillisecond;
		int currentCount;
		int totalCount;

		internal SimulationRateWindow(int windowMs)
		{
			this.windowMs = windowMs;
			completedBuckets = new Queue<(long, int)>(windowMs);
		}

		internal double Add(long elapsedMs, bool completedStep, double previousRate)
		{
			if (elapsedMs != currentMillisecond)
			{
				if (currentCount != 0) completedBuckets.Enqueue((currentMillisecond, currentCount));
				currentMillisecond = elapsedMs;
				currentCount = 0;
				while (completedBuckets.Count != 0 && elapsedMs - completedBuckets.Peek().Millisecond > windowMs)
					totalCount -= completedBuckets.Dequeue().Count;
			}
			if (completedStep)
			{
				currentCount++;
				totalCount++;
			}

			if (totalCount == 0) return 0;
			if (completedBuckets.Count == 0) return previousRate;
			return totalCount / (double)(elapsedMs - completedBuckets.Peek().Millisecond) * 1000;
		}
	}
}
