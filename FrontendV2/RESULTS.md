# Windows benchmark results

The frame statistics below retain the original recordings. In particular the raw long RAM-sync minima include developer snapshot time at shutdown. For the active interval comparison and the 9,088 TPS investigation, see [performance floors](FLOORS.md).

The complete per-run values are in [RUNS.csv](RUNS.csv). Rates pool equal work by elapsed time. For clean time-based tests the table uses the arithmetic mean. Median and percentiles are averages of run statistics. Each minimum is the lowest interval in either run. A dash means no full interval.

| Workload | Host | TPS | Median | p1 | p0.1 | Worst 100 ms | Worst 1 s | FPS |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 2,048 NAND | 1.2 | 25,806 | 25,746 | 21,570 | 21,570 | 20,091 | 21,989 | 152 |
| 2,048 NAND | 1.3 | 66,867 | 67,134 | 57,820 | 57,820 | 54,124 | 65,427 | 152 |
| ALU-8 input | 1.2 | 1,710,648 | 1,924,146 | 950,686 | 950,686 | 918,090 | 1,270,006 | 2,146 |
| ALU-8 input | 1.3 | 2,174,998 | 2,415,877 | 1,278,068 | 1,278,068 | 1,205,972 | 1,714,115 | 2,138 |
| Clean ALU-8 | 1.2 | 1,879,382 | 1,961,882 | 1,058,790 | 1,003,172 | 978,535 | 1,370,506 | 2,090 |
| Clean ALU-8 | 1.3 | 2,313,459 | 2,489,248 | 1,311,858 | 1,303,087 | 1,184,049 | 1,598,422 | 2,183 |
| Clean Empty08 | 1.2 | 0 | 0 | 0 | 0 | 0 | - | 2,888 |
| Clean Empty08 | 1.3 | 0 | 0 | 0 | 0 | 0 | - | 2,956 |
| Clean MEM-256 | 1.2 | 280,811 | 299,829 | 163,714 | 162,394 | 155,879 | 190,027 | 1,932 |
| Clean MEM-256 | 1.3 | 294,340 | 310,700 | 172,845 | 171,779 | 155,926 | 191,740 | 1,948 |
| Clean RAM-sync | 1.2 | 29,720 | 32,175 | 14,842 | 14,578 | 14,065 | 22,251 | 2,201 |
| Clean RAM-sync | 1.3 | 29,400 | 32,300 | 14,854 | 14,230 | 13,925 | 21,663 | 2,196 |
| Clean TTA32-SC | 1.2 | 773,355 | 785,224 | 665,797 | 665,797 | 665,797 | 734,826 | 441 |
| Clean TTA32-SC | 1.3 | 908,311 | 923,694 | 805,710 | 805,710 | 805,710 | 864,634 | 443 |
| Hydro32 | 1.2 | 328,778 | 328,454 | 282,106 | 275,305 | 272,958 | 298,123 | 484 |
| Hydro32 | 1.3 | 363,695 | 362,774 | 317,232 | 299,414 | 286,628 | 340,507 | 470 |
| Hydro32 | Headless | 482,141 | 485,286 | 445,516 | 436,174 | 402,004 | 454,725 | - |
| Long RAM-sync driven | 1.2 | 19,312 | 20,709 | 8,934 | 4,590 | 2,725 | 11,927 | 1,982 |
| Long RAM-sync driven | 1.3 | 19,316 | 20,696 | 8,890 | 5,459 | 1,989 | 12,146 | 2,018 |
| MEM-256 | 1.2 | 308,157 | 320,906 | 167,971 | 167,971 | 149,927 | 261,179 | 2,061 |
| MEM-256 | 1.3 | 300,263 | 298,174 | 188,786 | 188,786 | 181,976 | 224,385 | 2,132 |
| Mixed feedback | 1.2 | 601,137 | 606,306 | 481,903 | 481,903 | 419,611 | 565,058 | 145 |
| Mixed feedback | 1.3 | 723,719 | 727,450 | 650,112 | 650,112 | 626,360 | 693,095 | 146 |
| Quantum16 | 1.2 | 156,907 | 164,960 | 106,510 | 106,510 | 106,472 | 158,218 | 1,394 |
| Quantum16 | 1.3 | 165,246 | 169,134 | 116,615 | 116,615 | 116,256 | 164,608 | 1,472 |
| RAM-sync | 1.2 | 28,804 | 31,538 | 14,834 | 14,834 | 14,264 | 21,679 | 2,320 |
| RAM-sync | 1.3 | 30,013 | 33,753 | 13,670 | 13,670 | 12,262 | 22,282 | 2,384 |
| RAM-sync driven | 1.2 | 22,988 | 25,736 | 13,005 | 13,005 | 12,414 | 14,269 | 2,299 |
| RAM-sync driven | 1.3 | 23,221 | 26,606 | 10,662 | 10,662 | 9,088 | 17,704 | 2,363 |
| TTA32 input | 1.2 | 584,113 | 582,105 | 533,540 | 533,540 | 505,368 | 557,067 | 466 |
| TTA32 input | 1.3 | 666,243 | 665,638 | 632,024 | 632,024 | 609,779 | 638,374 | 476 |
| ThermalFlow | 1.2 | 359,435 | 363,814 | 273,610 | 272,250 | 250,399 | 302,732 | 476 |
| ThermalFlow | 1.3 | 418,153 | 420,557 | 371,825 | 366,225 | 361,448 | 386,230 | 468 |
| ThermalFlow | Headless | 528,372 | 530,132 | 449,222 | 421,082 | 394,581 | 448,383 | - |
| ZHT93 Pong | 1.2 | 181,348 | 188,508 | 144,188 | 144,188 | 142,605 | 157,201 | 1,233 |
| ZHT93 Pong | 1.3 | 189,468 | 195,624 | 147,399 | 147,399 | 137,586 | 165,221 | 1,212 |
| ZHT93 Pong | Headless | 309,604 | 310,906 | 292,806 | 292,806 | 279,527 | 297,964 | - |

Each rendered test uses a real Windows Unity player. Clean rows use the shipping player’s inherited benchmark command, with no developer stimulus. The other rows use instrumented builds. The clean TTA32-SC workspace has no loaded application. The short Quantum16 rows use the compute rerun after serialization, described in [qualification](QUALIFICATION.md).

| Application | Matched headless | v1.2 rendered | v1.3 rendered | Gain | Retention before / after |
|---|---:|---:|---:|---:|---:|
| ThermalFlow | 528,372 | 359,435 | 418,153 | +16.3% | 68.03% / 79.14% |
| Hydro32 | 482,141 | 328,778 | 363,695 | +10.6% | 68.19% / 75.43% |
| ZHT93 Pong | 309,604 | 181,348 | 189,468 | +4.5% | 58.57% / 61.20% |

| Program | Host | Retired packets/s | Programmed words/s |
|---|---|---:|---:|
| ThermalFlow | Headless | 28,160 | 991.1 |
| ThermalFlow | 1.2 | 19,156 | 608.2 |
| ThermalFlow | 1.3 | 22,286 | 695.7 |
| Hydro32 | Headless | 26,786 | 915.0 |
| Hydro32 | 1.2 | 18,265 | 600.4 |
| Hydro32 | 1.3 | 20,205 | 694.0 |

The matched ThermalFlow thresholds in whole TPS, rounded up, are Bronze 75% at 396,280, Silver 80% at 422,698, Gold 85% at 449,117, Platinum 90% at 475,535, Diamond 95% at 501,954, Legendary 98% at 517,805.
