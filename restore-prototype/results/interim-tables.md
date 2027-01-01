Runs: 367 recorded. Nonzero exits: 0. Check errors (files.sum, archive digests, 404s): 0.


#### large, No shaping

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 5.49 s (5.47 s–5.68 s) | 433 / 0 / 605 | 867.4 MB (archives serve both) | 876.0 MB | — | — | — |
| A. Resolution only (full cache, --force) | 1.79 s (1.74 s–1.81 s) | 0 / 0 / 0 | 0 B (archives serve both) | 0 B | — | — | — |
| B. From packages.sum | 3.50 s (3.34 s–3.83 s) | 0 / 0 / 468 | 0 B / 626.3 MB | 632.2 MB | 1 | — | — |
| B. From packages.sum, published archives | 5.88 s (5.75 s–6.02 s) | 0 / 0 / 468 | 0 B / 618.3 MB | 624.2 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 3.69 s (3.49 s–3.93 s) | 0 / 0 / 468 | 0 B / 626.3 MB | 632.3 MB | 1 | — | — |
| C. First restore | 8.75 s (8.65 s–9.38 s) | 0 / 164 / 1910 | 9.8 MB / 2.4 GB | 2.4 GB | 3 | — | — |
| D. Two streams | 9.13 s (9.07 s–9.22 s) | 0 / 1925 / 1521 | 114.8 MB / 2.3 GB | 2.4 GB | 5 | 5.41 s (5.28 s–5.96 s) | 8.79 s (8.69 s–8.86 s) |
| E. Only what is used | 2.83 s (2.81 s–2.89 s) | 0 / 1925 / 418 | 114.8 MB / 275.6 MB | 396.1 MB | 4 | 899 ms (864 ms–918 ms) | 2.69 s (2.67 s–2.75 s) |
| F. Partly present | 3.09 s (2.97 s–3.29 s) | 0 / 360 / 308 | 22.1 MB / 445.9 MB | 473.1 MB | 3 | 1.13 s (597 ms–1.22 s) | 2.92 s (2.80 s–3.12 s) |
- E against D: 2.0 GB saved (84%), 1103 fewer requests
- F against D: 1.9 GB saved (80%), 2778 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 4.19 s (4.17 s–4.41 s)
- A resolution only, RestoreTask: 491 ms (488 ms–505 ms); requests sent: 0

#### large, 20 ms, 100 Mbit/s

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 77.90 s (77.56 s–78.13 s) | 433 / 0 / 605 | 867.4 MB (archives serve both) | 903.4 MB | — | — | — |
| B. From packages.sum | 56.24 s (56.12 s–56.77 s) | 0 / 0 / 468 | 0 B / 626.3 MB | 651.0 MB | 1 | — | — |
| B. From packages.sum, published archives | 56.70 s (54.92 s–56.93 s) | 0 / 0 / 468 | 0 B / 618.3 MB | 643.1 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 56.34 s (56.14 s–56.71 s) | 0 / 0 / 468 | 0 B / 626.3 MB | 651.5 MB | 1 | — | — |
| C. First restore | 209.39 s (209.08 s–209.45 s) | 0 / 164 / 1910 | 9.8 MB / 2.4 GB | 2.5 GB | 3 | — | — |
| D. Two streams | 208.70 s (208.44 s–208.90 s) | 0 / 1925 / 1521 | 114.8 MB / 2.3 GB | 2.5 GB | 5 | 56.32 s (54.26 s–60.40 s) | 208.51 s (208.24 s–208.71 s) |
| E. Only what is used | 35.96 s (35.94 s–35.99 s) | 0 / 1925 / 418 | 114.8 MB / 275.6 MB | 407.1 MB | 4 | 24.22 s (23.39 s–25.16 s) | 35.82 s (35.80 s–35.85 s) |
| F. Partly present | 42.67 s (42.56 s–42.71 s) | 0 / 360 / 308 | 22.1 MB / 445.9 MB | 486.0 MB | 3 | 3.43 s (3.28 s–3.50 s) | 42.49 s (42.42 s–42.55 s) |
- E against D: 2.0 GB saved (84%), 1103 fewer requests
- F against D: 1.9 GB saved (80%), 2778 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 76.51 s (76.28 s–76.68 s)

#### large, 100 ms, 20 Mbit/s

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 378.25 s (377.95 s–378.45 s) | 433 / 0 / 605 | 867.4 MB (archives serve both) | 907.2 MB | — | — | — |
| B. From packages.sum | 272.64 s (272.58 s–272.78 s) | 0 / 0 / 468 | 0 B / 626.3 MB | 653.6 MB | 1 | — | — |
| B. From packages.sum, published archives | 270.41 s (270.17 s–270.51 s) | 0 / 0 / 468 | 0 B / 618.3 MB | 645.1 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 272.61 s (272.55 s–272.81 s) | 0 / 0 / 468 | 0 B / 626.3 MB | 653.5 MB | 1 | — | — |
| C. First restore | 1038.13 s (1037.17 s–1038.23 s) | 0 / 164 / 1910 | 9.8 MB / 2.4 GB | 2.5 GB | 3 | — | — |
| D. Two streams | 1034.15 s (1033.97 s–1034.17 s) | 0 / 1925 / 1521 | 114.8 MB / 2.3 GB | 2.5 GB | 5 | 346.92 s (334.22 s–396.79 s) | 1034.00 s (1033.79 s–1034.02 s) |
| E. Only what is used | 171.79 s (171.78 s–171.91 s) | 0 / 1925 / 418 | 114.8 MB / 275.6 MB | 409.3 MB | 4 | 144.73 s (139.18 s–147.52 s) | 171.67 s (171.65 s–171.78 s) |
| F. Partly present | 204.95 s (204.79 s–205.19 s) | 0 / 360 / 308 | 22.1 MB / 445.9 MB | 489.4 MB | 3 | 16.50 s (14.50 s–17.11 s) | 204.81 s (204.66 s–205.05 s) |
- E against D: 2.0 GB saved (84%), 1103 fewer requests
- F against D: 1.9 GB saved (80%), 2778 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 376.92 s (376.65 s–377.12 s)

#### medium, No shaping

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 2.07 s (2.06 s–2.37 s) | 96 / 0 / 109 | 83.9 MB (archives serve both) | 84.9 MB | — | — | — |
| A. Resolution only (full cache, --force) | 1.23 s (1.23 s–1.24 s) | 0 / 0 / 0 | 0 B (archives serve both) | 0 B | — | — | — |
| B. From packages.sum | 914 ms (895 ms–964 ms) | 0 / 0 / 97 | 0 B / 72.7 MB | 73.8 MB | 1 | — | — |
| B. From packages.sum, published archives | 1.33 s (1.31 s–1.36 s) | 0 / 0 / 97 | 0 B / 71.7 MB | 72.8 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 933 ms (882 ms–970 ms) | 0 / 0 / 97 | 0 B / 72.7 MB | 73.8 MB | 1 | — | — |
| C. First restore | 1.29 s (1.18 s–1.35 s) | 0 / 26 / 492 | 1.7 MB / 208.9 MB | 213.1 MB | 2 | — | — |
| D. Two streams | 1.58 s (1.47 s–1.66 s) | 0 / 492 / 428 | 30.4 MB / 178.4 MB | 212.1 MB | 3 | 1.03 s (773 ms–1.21 s) | 1.47 s (1.36 s–1.54 s) |
| E. Only what is used | 370 ms (352 ms–387 ms) | 0 / 492 / 92 | 30.4 MB / 8.9 MB | 40.6 MB | 3 | 261 ms (236 ms–273 ms) | 281 ms (262 ms–298 ms) |
| F. Partly present | 626 ms (614 ms–633 ms) | 0 / 141 / 132 | 9.0 MB / 69.7 MB | 80.2 MB | 3 | 348 ms (188 ms–376 ms) | 526 ms (512 ms–531 ms) |
- E against D: 169.5 MB saved (81%), 336 fewer requests
- F against D: 130.2 MB saved (62%), 647 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 1.09 s (1.07 s–1.41 s)
- A resolution only, RestoreTask: 271 ms (259 ms–276 ms); requests sent: 0

#### medium, 20 ms, 100 Mbit/s

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 9.60 s (9.45 s–9.83 s) | 96 / 0 / 109 | 83.9 MB (archives serve both) | 87.0 MB | — | — | — |
| B. From packages.sum | 7.34 s (7.30 s–7.44 s) | 0 / 0 / 97 | 0 B / 72.7 MB | 75.4 MB | 1 | — | — |
| B. From packages.sum, published archives | 7.62 s (7.59 s–7.65 s) | 0 / 0 / 97 | 0 B / 71.7 MB | 74.5 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 7.34 s (7.25 s–7.60 s) | 0 / 0 / 97 | 0 B / 72.7 MB | 75.4 MB | 1 | — | — |
| C. First restore | 19.11 s (19.08 s–19.16 s) | 0 / 26 / 492 | 1.7 MB / 208.9 MB | 219.7 MB | 2 | — | — |
| D. Two streams | 18.98 s (18.91 s–19.01 s) | 0 / 492 / 428 | 30.4 MB / 178.4 MB | 218.5 MB | 3 | 5.82 s (5.53 s–6.06 s) | 18.87 s (18.80 s–18.89 s) |
| E. Only what is used | 3.96 s (3.93 s–4.00 s) | 0 / 492 / 92 | 30.4 MB / 8.9 MB | 41.8 MB | 3 | 3.43 s (3.38 s–3.47 s) | 3.86 s (3.81 s–3.88 s) |
| F. Partly present | 7.37 s (7.32 s–7.43 s) | 0 / 141 / 132 | 9.0 MB / 69.7 MB | 82.7 MB | 3 | 1.32 s (1.29 s–1.36 s) | 7.25 s (7.22 s–7.32 s) |
- E against D: 169.5 MB saved (81%), 336 fewer requests
- F against D: 130.2 MB saved (62%), 647 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 8.65 s (8.49 s–8.83 s)

#### medium, 100 ms, 20 Mbit/s

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 39.89 s (39.66 s–39.91 s) | 96 / 0 / 109 | 83.9 MB (archives serve both) | 87.8 MB | — | — | — |
| B. From packages.sum | 32.81 s (32.75 s–32.84 s) | 0 / 0 / 97 | 0 B / 72.7 MB | 76.1 MB | 1 | — | — |
| B. From packages.sum, published archives | 32.70 s (32.66 s–32.73 s) | 0 / 0 / 97 | 0 B / 71.7 MB | 75.1 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 32.81 s (32.77 s–32.88 s) | 0 / 0 / 97 | 0 B / 72.7 MB | 76.1 MB | 1 | — | — |
| C. First restore | 92.52 s (92.03 s–92.54 s) | 0 / 26 / 492 | 1.7 MB / 208.9 MB | 220.1 MB | 2 | — | — |
| D. Two streams | 91.78 s (91.76 s–91.81 s) | 0 / 492 / 428 | 30.4 MB / 178.4 MB | 219.1 MB | 3 | 32.50 s (30.60 s–33.37 s) | 91.68 s (91.66 s–91.71 s) |
| E. Only what is used | 18.50 s (18.30 s–18.98 s) | 0 / 492 / 92 | 30.4 MB / 8.9 MB | 41.9 MB | 3 | 17.05 s (16.65 s–17.10 s) | 18.40 s (18.17 s–18.90 s) |
| F. Partly present | 35.11 s (35.07 s–35.22 s) | 0 / 141 / 132 | 9.0 MB / 69.7 MB | 82.8 MB | 3 | 5.96 s (5.84 s–6.41 s) | 35.01 s (34.98 s–35.13 s) |
- E against D: 169.5 MB saved (81%), 336 fewer requests
- F against D: 130.2 MB saved (62%), 647 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 38.92 s (38.71 s–38.93 s)

#### small, No shaping

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 994 ms (990 ms–1.00 s) | 3 / 0 / 2 | 978.1 KB (archives serve both) | 995.7 KB | — | — | — |
| A. Resolution only (full cache, --force) | 786 ms (780 ms–799 ms) | 0 / 0 / 0 | 0 B (archives serve both) | 0 B | — | — | — |
| B. From packages.sum | 187 ms (184 ms–190 ms) | 0 / 0 / 2 | 0 B / 955.7 KB | 975.7 KB | 1 | — | — |
| B. From packages.sum, published archives | 198 ms (197 ms–209 ms) | 0 / 0 / 2 | 0 B / 972.1 KB | 992.2 KB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 186 ms (184 ms–188 ms) | 0 / 0 / 2 | 0 B / 955.7 KB | 975.6 KB | 1 | — | — |
| C. First restore | 913 ms (852 ms–925 ms) | 0 / 1 / 135 | 65.5 KB / 47.1 MB | 48.0 MB | 2 | — | — |
| D. Two streams | 951 ms (910 ms–956 ms) | 0 / 135 / 105 | 7.8 MB / 39.3 MB | 48.3 MB | 3 | 185 ms (171 ms–211 ms) | 844 ms (810 ms–852 ms) |
| E. Only what is used | 239 ms (239 ms–241 ms) | 0 / 135 / 2 | 7.8 MB / 430.4 KB | 8.8 MB | 3 | 150 ms (140 ms–155 ms) | 156 ms (155 ms–158 ms) |
| F. Partly present | 89 ms (89 ms–94 ms) | 0 / 0 / 0 | 0 B / 0 B | 0 B | 0 | 0 ms (0 ms–0 ms) | 0 ms (0 ms–0 ms) |
- E against D: 38.9 MB saved (82%), 103 fewer requests
- F against D: 47.1 MB saved (100%), 240 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 449 ms (445 ms–453 ms)
- A resolution only, RestoreTask: 234 ms (233 ms–239 ms); requests sent: 0

#### small, 20 ms, 100 Mbit/s

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 1.42 s (1.38 s–1.47 s) | 3 / 0 / 2 | 978.1 KB (archives serve both) | 1.0 MB | — | — | — |
| B. From packages.sum | 510 ms (448 ms–537 ms) | 0 / 0 / 2 | 0 B / 955.7 KB | 987.3 KB | 1 | — | — |
| B. From packages.sum, published archives | 502 ms (462 ms–509 ms) | 0 / 0 / 2 | 0 B / 972.1 KB | 1.0 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 493 ms (474 ms–522 ms) | 0 / 0 / 2 | 0 B / 955.7 KB | 987.1 KB | 1 | — | — |
| C. First restore | 5.19 s (5.15 s–5.22 s) | 0 / 1 / 135 | 65.5 KB / 47.1 MB | 49.4 MB | 2 | — | — |
| D. Two streams | 5.17 s (5.13 s–5.25 s) | 0 / 135 / 105 | 7.8 MB / 39.3 MB | 49.7 MB | 3 | 1.03 s (1.03 s–1.05 s) | 5.05 s (5.00 s–5.10 s) |
| E. Only what is used | 1.24 s (1.19 s–1.29 s) | 0 / 135 / 2 | 7.8 MB / 430.4 KB | 9.0 MB | 3 | 1.01 s (998 ms–1.02 s) | 1.13 s (1.10 s–1.14 s) |
| F. Partly present | 96 ms (94 ms–120 ms) | 0 / 0 / 0 | 0 B / 0 B | 730 B | 0 | 0 ms (0 ms–0 ms) | 0 ms (0 ms–0 ms) |
- E against D: 38.9 MB saved (82%), 103 fewer requests
- F against D: 47.1 MB saved (100%), 240 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 849 ms (820 ms–876 ms)

#### small, 100 ms, 20 Mbit/s

| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A. Baseline, cold | 2.78 s (2.74 s–2.89 s) | 3 / 0 / 2 | 978.1 KB (archives serve both) | 1.0 MB | — | — | — |
| B. From packages.sum | 1.50 s (1.48 s–1.53 s) | 0 / 0 / 2 | 0 B / 955.7 KB | 1.0 MB | 1 | — | — |
| B. From packages.sum, published archives | 1.46 s (1.45 s–1.56 s) | 0 / 0 / 2 | 0 B / 972.1 KB | 1.0 MB | 1 | — | — |
| B. From packages.sum, HTTP/1.1 | 1.48 s (1.45 s–1.49 s) | 0 / 0 / 2 | 0 B / 955.7 KB | 1.0 MB | 1 | — | — |
| C. First restore | 22.18 s (22.13 s–22.22 s) | 0 / 1 / 135 | 65.5 KB / 47.1 MB | 49.6 MB | 2 | — | — |
| D. Two streams | 22.33 s (22.22 s–22.43 s) | 0 / 135 / 105 | 7.8 MB / 39.3 MB | 49.9 MB | 3 | 4.68 s (4.67 s–4.71 s) | 22.23 s (22.13 s–22.34 s) |
| E. Only what is used | 5.22 s (5.21 s–5.26 s) | 0 / 135 / 2 | 7.8 MB / 430.4 KB | 9.0 MB | 3 | 4.66 s (4.60 s–4.70 s) | 5.14 s (5.12 s–5.17 s) |
| F. Partly present | 91 ms (89 ms–128 ms) | 0 / 0 / 0 | 0 B / 0 B | 610 B | 0 | 0 ms (0 ms–0 ms) | 0 ms (0 ms–0 ms) |
- E against D: 38.9 MB saved (82%), 103 fewer requests
- F against D: 47.1 MB saved (100%), 240 fewer requests
- A RestoreTask time (measured, from -clp:PerformanceSummary): 2.23 s (2.19 s–2.29 s)

### Fetched packages against the ground truth

| Project | Run | Packages with bodies | Fetched, not used | Bytes of bodies not used | Used, not fetched | Extra tail requests | List entries | IDs at more than one version |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| large | B | 468 | 0 | 0 B | 0 | 0 | — | — |
| large | Bpub | 468 | 0 | 0 B | 0 | 0 | — | — |
| large | C | 1910 | 1442 | 1.8 GB | 0 | 1 | 1910 | 312 |
| large | D | 1910 | 1442 | 1.7 GB | 0 | 15 | — | — |
| large | E | 462 | 0 | 0 B | 0 | 15 | — | — |
| large | F | 360 | 225 | 126.8 MB | 0 | 0 | — | — |
| medium | B | 97 | 0 | 0 B | 0 | 0 | — | — |
| medium | Bpub | 97 | 0 | 0 B | 0 | 0 | — | — |
| medium | C | 492 | 396 | 136.3 MB | 1 (asp.versioning.http 10.2.3) | 0 | 492 | 76 |
| medium | D | 492 | 396 | 112.1 MB | 1 (asp.versioning.http 10.2.3) | 0 | — | — |
| medium | E | 96 | 0 | 0 B | 1 (asp.versioning.http 10.2.3) | 0 | — | — |
| medium | F | 141 | 111 | 45.6 MB | 1 (asp.versioning.http 10.2.3) | 0 | — | — |
| small | B | 2 | 0 | 0 B | 0 | 0 | — | — |
| small | Bpub | 2 | 0 | 0 B | 0 | 0 | — | — |
| small | C | 135 | 133 | 46.2 MB | 0 | 0 | 135 | 11 |
| small | D | 135 | 133 | 38.5 MB | 0 | 0 | — | — |
| small | E | 2 | 0 | 0 B | 0 | 0 | — | — |
| small | F | 0 | 0 | 0 B | 0 | 0 | — | — |

### Tails that don't fit in 64 KiB

| Set | Packages | Don't fit | Largest tail |
| --- | --- | --- | --- |
| All repacked packages | 2067 | 14 | 234.7 KB |
| large, packages restore selects | 468 | 2 (openiddict 7.10.1, openiddict.aspnetcore 7.10.1) | 80.2 KB |
| medium, packages restore selects | 97 | 0 | 48.0 KB |
| small, packages restore selects | 2 | 0 | 24.5 KB |

Not fitting: microsoft.net.native.compiler 1.7.6 (234.7 KB), microsoft.netcore.universalwindowsplatform 6.2.14 (112.9 KB), microsoft.net.native.sharedlibrary-x64 1.7.3 (110.0 KB), microsoft.net.native.sharedlibrary-arm 1.7.3 (110.0 KB), microsoft.net.native.sharedlibrary-x86 1.7.3 (109.4 KB), runtime.win10-arm64.microsoft.net.native.sharedlibrary 2.2.8-rel-31116-00 (104.7 KB), runtime.win10-x64.microsoft.net.native.sharedlibrary 2.2.8-rel-31116-00 (104.1 KB), runtime.win10-arm.microsoft.net.native.sharedlibrary 2.2.8-rel-31116-00 (104.0 KB), runtime.win10-x86.microsoft.net.native.sharedlibrary 2.2.8-rel-31116-00 (104.0 KB), openiddict.aspnetcore 7.10.1 (80.2 KB), runtime.win10-arm.microsoft.net.native.compiler 2.2.12-rel-31116-00 (75.5 KB), runtime.win10-x64.microsoft.net.native.compiler 2.2.12-rel-31116-00 (74.0 KB), runtime.win10-x86.microsoft.net.native.compiler 2.2.12-rel-31116-00 (74.0 KB), openiddict 7.10.1 (67.9 KB)
