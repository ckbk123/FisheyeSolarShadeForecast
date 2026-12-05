# Four-site checkerboard fits

These fixtures contain the accepted corner observations from Test 1 of the December 4, 2026 retest. Their source files are `work/field-results/s1/calibration/observations.json` through `s4/calibration/observations.json` in the retest evidence archive. Each file retains the original image names, SHA-256 hashes, EXIF-oriented corner coordinates, detector settings and board geometry. Paths have been shortened to image basenames.

| Site | Accepted / supplied | RMSE (px) | Fitted full field (°) |
| --- | ---: | ---: | ---: |
| 1 · Paul Sabatier I4 | 11 / 12 | 4.71 | 185.84 |
| 2 · LAAS battery roof | 12 / 12 | 2.26 | 186.66 |
| 3 · Adream / Pélican | 12 / 13 | 2.58 | 183.447 |
| 4 · Maison Libellules | 13 / 13 | 1.30 | 174.88 |

The test refits the optical model, reprojects all 54 observed intersections per accepted board, and derives the camera profile through the same solver and validator used after **Calibrate** detects corners. It compares results at the report’s displayed precision, including the three-decimal Pélican field quoted in its text. The full field is twice the maximum fitted incident angle. How much of the sky is usable in a particular photo also depends on the photo boundary and mask.

The supplied counts describe the archived detector run with a 6 × 9 board at 22.7 mm. That run rejected `20260113_141904.jpg` at Site 1 and `20250926_093338.jpg` at Site 3. Rechecking detection rates requires the original JPEGs. The corner replay runs offline from a clean checkout.
