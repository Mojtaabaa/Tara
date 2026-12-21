# P1-05 — Weighted Round Robin

Custom policy `WeightedRoundRobin` in `TARA.Balancing` reads destination `Metadata.Weight` (1..100).

Sandbox cluster `cluster-lb-wrr` uses weights **90 / 10** on mocks `5101` / `5102`.

Unit test `WeightedRoundRobinTests` asserts stable distribution within **±5%** over 1000 picks.

```powershell
.\scripts\Run-P1BalancingSmoke.ps1
```