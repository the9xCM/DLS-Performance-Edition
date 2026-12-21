| Equal ticks | Base TPS | RC TPS | Change |
|---|---:|---:|---:|
| Empty08 | 36,063,131 | 36,257,822 | +0.5% |
| Deep08 | 362,713 | 354,645 | -2.2% |
| Fanout08 | 85,038 | 85,446 | +0.5% |
| Nand08 | 92,064 | 92,203 | +0.2% |
| Registers08 | 6,305 | 6,234 | -1.1% |
| MEM-256 | 462,706 | 450,985 | -2.5% |
| RAM-sync | 38,532 | 37,558 | -2.5% |
| ALU-8 | 352,236 | 354,756 | +0.7% |
| ADDER-8 | 1,168,814 | 1,187,840 | +1.6% |
| BuzzTest | 1,009,255 | 1,025,919 | +1.7% |
| ADD-OSC | 70,428,814 | 70,689,278 | +0.4% |
| FEEDBACK-INDEPENDENT | 306,952 | 302,452 | -1.5% |
| FEEDBACK-LINKED | 264,292 | 266,341 | +0.8% |
| FEEDBACK-LONG | 1,093,304 | 1,094,516 | +0.1% |
| FEEDBACK-MIXED | 1,090,939 | 1,089,317 | -0.1% |
| FEEDBACK-SINGLE | 38,144,632 | 38,021,750 | -0.3% |
| SUBLEQ-16 Debugged Pro | 1,881,153 | 1,849,611 | -1.7% |
| TTA32-SC | 1,098,744 | 1,403,934 | +27.8% |

| Sustained | Base median | RC median | Change | Base min | RC min | Change |
|---|---:|---:|---:|---:|---:|---:|
| Empty08 | 97,134,358 | 96,527,700 | -0.6% | 36,530,621 | 37,241,362 | +1.9% |
| Deep08 | 391,564 | 383,174 | -2.1% | 359,360 | 359,380 | +0.0% |
| Fanout08 | 87,559 | 87,181 | -0.4% | 85,633 | 84,060 | -1.8% |
| Nand08 | 92,081 | 91,225 | -0.9% | 88,488 | 87,444 | -1.2% |
| MEM-256 | 473,681 | 458,328 | -3.2% | 453,988 | 450,256 | -0.8% |
| ALU-8 | 352,917 | 362,209 | +2.6% | 334,603 | 356,367 | +6.5% |
| ADDER-8 | 1,179,013 | 1,187,166 | +0.7% | 1,098,676 | 1,159,976 | +5.6% |
| BuzzTest | 3,024,283 | 2,769,892 | -8.4% | 516,841 | 605,316 | +17.1% |
| ADD-OSC | 71,222,506 | 70,726,035 | -0.7% | 69,672,344 | 68,602,194 | -1.5% |
| FEEDBACK-INDEPENDENT | 306,057 | 304,759 | -0.4% | 296,319 | 287,540 | -3.0% |
| FEEDBACK-LINKED | 268,640 | 271,043 | +0.9% | 264,490 | 257,288 | -2.7% |
| FEEDBACK-LONG | 1,094,835 | 1,104,082 | +0.8% | 935,051 | 949,777 | +1.6% |
| FEEDBACK-MIXED | 1,100,968 | 914,403 | -16.9% | 1,067,537 | 721,105 | -32.5% |
| FEEDBACK-SINGLE | 36,852,681 | 38,355,446 | +4.1% | 35,196,598 | 37,724,700 | +7.2% |

## Follow-up of low intervals

The tables above retain the original 60–63 comparison, with the final core and native libraries. They predate the Unity-only pin change. In six additional unpinned pairs, the FEEDBACK-MIXED median was 1,088,194 versus 1,085,355 and the minimum was 934,993 versus 966,287. The original 32.5% minimum loss did not persist. BuzzTest also recovered. See supplemental.txt and stats.py.

MEM-256 has no KEY in its hierarchy. Both arms use the same 7117a47f… native evaluator. The candidate adds layout selection and a bound-call branch in the managed core. The original unpinned follow-up remained about 5% lower. With process affinity fixed to logical processor 4, six 12-window runs per arm showed a median of 448,052 versus 446,657 but minima of 435,691 versus 392,815. A short three-way test recorded a candidate window of 295,026. None of these low observations was discarded.

The longer control uses all six orders of A, A′ and B, with both A arms running the identical v1.1.0 managed binary. Each process warms up for 262,144 ticks then measures 100 successive intervals of at least 100 ms in 512-tick chunks. The test checks total native work and zero increase in idle skips. Each arm has 600 windows. The one-second approximation is the minimum rolling harmonic mean of ten successive rates within a run. The nearest-rank 0.1 percentile is the minimum at this sample size.

| MEM-256 | Median | P1 | P0.1 / min | Worst ~1 s |
|---|---:|---:|---:|---:|
| A | 430,578 | 378,334 | 329,584 | 381,555 |
| A′ | 455,549 | 398,556 | 334,640 | 411,364 |
| B | 435,817 | 401,020 | 368,138 | 409,325 |

The candidate had a median paired run-median change of +0.43% against A and a median paired minimum change of +5.71%. Against A′ the pooled median was 4.3% lower and the rolling minimum 0.5% lower. The controls differ by more than these gaps. No repeatable sustained deterioration comparable to the rejected universal evaluator is established. This is a bounded observation on a shared desktop. The isolated low windows remain unexplained. Do not infer a guaranteed worst-case rate. Retain long interleaved duplicate controls for future testing. See memlong.txt, mem-controls.txt, pinned.txt and memory-floors.txt.
