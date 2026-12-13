# What to expect from the field photos

The Pélican image provides a check on the app’s western coverage. The Site 1 image provides a check on the effect of entering the opposite phone tilt. Only the first has an independently traced image boundary. For Site 1 there is an hourly sensor reading, but the phone’s physical orientation is still uncertain. The [December 4 retest](<Vincent Boitier – SolarShade retest and action plan.docx>) records the original comparisons against SolarShade 0.3.22 (`f6c1dd4`).

## Repeatable expectations

| Case | Inputs held fixed | Expected result |
| --- | --- | --- |
| Four-site checkerboard fits, report test 1 | Accepted Samsung corner coordinates, 6 × 9 inner corners, 22.7 mm pitch | Paul Sabatier 11 boards / 185.84° full field, LAAS 12 / 186.66°, Pélican 12 / 183.447°, Libellules 13 / 174.88°. The last set supports only 87.44° off-axis. These values describe the board coverage of each fit. [Board counts, errors and observations](../../src/OmnicalibFisheyeLensParameterExtractor/tests/SolarShade.Calibration.Tests/Fixtures/VincentFourSites/README.md) |
| Site 1 afternoon, test 3 | Same January 2026 roof mask, 2023-06-24 16:00–17:00 CEST, 28° panel, historical image-bottom bearing 235° true | With the panel front at 55° true, the unshaded beam is 372.8 W/m². The historical phone tilt blocks it throughout the hour. Turning the lens end uphill admits the full beam. At a 235° panel bearing the corresponding beam is 851.2 W/m². [Site 1 inputs and conventions](../../src/ShadingCorrectionApplication/Tests/Fixtures/PaulSabatier/README.md) |
| Pélican annual solar path, test 10 | Original JPEG, flat phone, north at image top, 180° optical field, 2023 in Paris civil time | The independently traced image rim admits all 266,481 daylight minute centers. The 0.3.22 automatic disk excluded 14,505 in the west and zero in the east. The regression now requires zero misses on both sides using the calibrated optical field alone. At the June solstice the noon track crosses the fitted meridian at x = 1537.10 px. [Photo, rim and overlay references](../../src/ApplicationFrontend/Tests/Fixtures/Pelican/README.md) |
| Pélican morning and afternoon masks, test 7 | Original imported PNGs, same geometry and weather | The left-visible mask passes the morning beam and blocks the afternoon beam. Its true complement restores the white-reference beam and diffuse components when added interval by interval. The two hand-drawn halves leave 98,237 white-reference pixels uncovered. An all-black control returns zero shaded irradiance. [Mask tests](../../src/ApplicationFrontend/Tests/PelicanMaskTests.cs) |
| Pélican clearing, test 8 | Flat receiver and uniform diffuse sky, 120° full opening | The receiver-weighted diffuse transmission is sin²(60°) = 0.75. The tests allow 0.001 for pixels and sky sampling. Reducing the optical field leaves uncertainty about the outer sky. Marking that annulus black makes it a known obstruction. |
| Pélican sunset export, test 9 | Real white reference and NASA POWER hourly input, 2025-05-01 18:00–19:00 UTC | The source GHI is 24.33 W/m². The horizontal beam is zero and diffuse is 25.42 W/m². The unshaded flat panel therefore receives 25.42 W/m². The historical white-mask result is 25.342 W/m². The optical field alone gives 25.42 W/m². The beam factor is blank. Both factors are blank in the following dark hour. [Desktop export test](../../src/ApplicationFrontend/Tests/IrradianceDataExportTests.cs) |

## Repeat the sunset case in SolarShade

1. Open a freshly extracted sharing copy. From **Images & calibration**, choose `site.jpg`, load `camera-profile.json`, then use **Import mask…** to select `sky-mask_no shad.png` with white as sky. The [Pélican fixture folder](../../src/ApplicationFrontend/Tests/Fixtures/Pelican/) contains all four files for this replay.
2. Set the phone and panel level with their tops pointing north. Enter the coordinates from the weather file exactly, latitude `43.56211301102519` and longitude `1.477605970001264`. Use elevation 0 m, the Paris time zone and Hay–Davies. In **Refine edge…**, set 180° full field and choose **Use edge for shading**.
3. Under **Data source**, upload `twilight-weather.csv` from the same folder. Click **Update results**, then **Export data**. Select all panel and horizontal weather columns. Compare the row starting at 18:00 UTC (20:00 in Paris) with the values above. The values in the workbook are interval means in W/m².

Run the automated cases from the project root after a Release build.

```powershell
dotnet test SolarShade.sln -c Release --no-build --no-restore --filter "FullyQualifiedName~Pelican|FullyQualifiedName~PaulSabatierPhotoTests|FullyQualifiedName~VincentFourSiteCalibrationTests"
```

## What the measurements can settle

The Site 1 pyranometer averaged **693.80 W/m² total on the panel** over 1,000 logger samples in that June hour. In the workbook the row is labeled by its end, 17:00 CEST. At the 55° panel bearing the two photo reconstructions yield **26.4 and 434.0 W/m² total**, respectively. At 235° they yield **13.7 and 958.9 W/m²**. The sensor does not isolate beam. Its absolute calibration, the logger clock and the capture orientation still limit an absolute comparison. A reference target with a measured bearing and elevation would let us test which pose puts the Sun in the right place. [Local measurement workbook, cells A4193–B4193](<../../Hindcast Evaluation/measurements/site1/HourlyIrradiance_2023.xlsx>) · [Local processing notes](<../../Hindcast Evaluation/measurements/site1/Processing notes.txt>)

For Pélican the report’s annual clear-mask calculation isolates the cost of the disk placement. Changing only the disk to the traced rim raises modeled annual irradiation from **1436.84 to 1440.12 kWh/m²** flat, **1622.79 to 1636.20** facing south at 45°, and **1170.31 to 1205.12** facing west at 45°. The west case recovers 34.81 kWh/m². These are archived model runs. The automated suite recalculates annual directional coverage and tests irradiance on selected source hours. The full annual comparison is in `work/workflow/rim-energy-results.json` in the [local companion archive](<SolarShade retest evidence.zip>).

The November 20° south row still differs by 10.6 kWh/m², the duplicated 160° label lacks a verified second angle, and the IRIT slat openings lack pixel-level labels. Keep these as open comparisons until the original settings or field labels are available. The six PVGIS annual values use different weather and sky models and include ground reflection on tilted panels. They support component comparisons when assumptions are matched. The local hindcast archive also has measured panel totals for Sites 2 and 4, with outstanding sensor and placement questions. [Local measurement inventory](<../../Hindcast Evaluation/measurements/README.md>)

## Git changes that affect interpretation

| Git history | Consequence for these tests |
| --- | --- |
| [Calibration audit](../../docs/CALIBRATION_AUDIT_2026-11-24.md), `2c975f3`, followed by study-edge changes in `25768a1` and `991f9a4` | The fitted optical center, checkerboard-supported angle and brightness-detected disk are separate inputs. Increasing the angular limit alone cannot recenter a displaced footprint. |
| [Overlay convention](../../docs/SOLAR_OVERLAY_CONVENTION.md), `d41e793`, legacy pose handling in `4a8276e` and orientation transfer in `9972351` | A verified projection for an entered pose still depends on which phone edge pointed uphill. Keep photo heading and panel front bearing explicit. |
| Photo-bound mask storage and import, `670490d`, `931f62e` and `f1ec95f` | Import the supplied binary patterns. Running segmentation on a painted photograph changes the input to the shading calculation. |
| Source irradiance and export, `8ba98e3` and `89409ec`, followed by explicit sky model names in `05666bf` | Match physical interval bounds, preserve source GHI separately, and identify the diffuse model before comparing transmission or energy. |
