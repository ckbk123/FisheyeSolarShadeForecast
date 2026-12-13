# Pélican roof photo and mask controls

These inputs reproduce the Pélican cases in Vincent Boitier’s December 4 retest. All pixel coordinates use the 3000 × 4000 display orientation, with the origin at the upper left. The recorded setup places a level Samsung 235° phone lens on the roof at 43.56211301102519° N, 1.477605970001264° E, with north at the image top and east at the left. The replay assumes an elevation of 0 m.

## Source files

The companion evidence archive contains `work/mail/toit adream.zip`. Its `toit adream/photo site/site 20250926_093230.jpg` is copied here as `site.jpg`, SHA-256 `409c457078833d969a6a9fbf94d5e79683bff06ed3876ee8d944f4edc485a8ac`. The five mask PNGs keep their original filenames from `toit adream/adream_masques/`. Importing the JPEG and PNG together exercises the application’s orientation handling and automatic disk finder.

The camera profile and YAML come from `work/field-results/s3/calibration/`. Twelve accepted boards gave a fitted center of (1537.10, 1983.55) px and a full angular extent of 183.447°. The December refit uses 22.7 mm squares. The 22 mm archived fit used for the report's energy calculations agrees in principal point and radial coefficients to within 0.000001 in their native units. The tests select a 180° full optical field.

## Where the Sun should appear

The October audit traced the visible scene-to-housing seam independently of the detector. The `s3-samsung-235 / 20250926_093230.jpg` row of `work/reference/mask-disk-comparison.csv` gives a rim centered at (1551.38, 1956.29) with radius 1182.63 px. The trace measures the image boundary. A surveyed angular target would be needed to validate absolute alignment to the roof.

Test 10’s `work/workflow/projection.json` records all 266,481 above-horizon minute midpoints during the 2023 French civil year. The traced circle admits all of them. The released 0.3.22 disk excluded 14,505 western minutes and zero eastern minutes. The regression retains those exact historical disk parameters as a clipping control, then detects the disk anew on the JPEG. A detector that recovers the missing western rays can pass. A disk enlarged to include the housing is checked against the independent seam. The 178 px ceiling rounds up the historical maximum boundary deviation (center separation plus absolute radius error).

At 11:55:50.805 UTC on June 21, 2023, the Sun crosses the fitted meridian. Four hours either side, the native overlay should pass through (902.08, 2005.93) and (2172.11, 2005.93) px. The 0.02 px coordinate tolerance accounts for the precision of the archived software replay. It applies to these inputs and the entered pose.

## What the mask and weather cases establish

The two separately drawn side masks leave 98,237 pixels of the white reference uncovered and have no overlap. A true complement is constructed within that reference as white AND NOT left. For a true pair, hourly shaded beam and diffuse sum to their white-reference components. At night a transmission ratio with a zero incoming component is undefined.

For a flat receiver under uniform sky brightness, the diffuse fraction through a 60° zenith cone is sin²(60°) = 0.75. Both the imported 120° clearing and a white mask restricted to 120° full FOV approximate that value. An observed black annulus is obstruction. Rays beyond the optical field are unknown and contribute to the possible upper bound.

The representative weather rows come from NASA POWER’s archived `work/numeric/nasa-exact2025.json`. They are direct horizontal, diffuse horizontal and source global horizontal in W/m², labeled at the UTC start of each hour. The two-row `twilight-weather.csv` preserves the values at keys `2025050118` and `2025050119` for replay through the desktop app. Its dataset timestamp is the archived response file’s write time, rounded to a second. The report’s seasonal and annual energy totals cover longer periods.

## Manual coverage correction

Preview 0.3.23 keeps the automatic disk as the default and allows a separate photo-pixel disk in **Refine edge**. Enter the traced center and radius above with 180° full optical FOV, choose **Use edge for shading**, then **Update results**. Orange dashes show photo coverage; the green optical limit retains the fitted principal point.

[ManualCoverageDiskTests](../../ManualCoverageDiskTests.cs) saves those values through the desktop controls and verifies the production projection metadata, zero east/west misses over all 266,481 daylight samples, the unchanged June meridian, reopening, automatic reset and photo isolation. The twilight white-mask replay recovers 25.42 W/m² from 25.341955 W/m². AI-derived masks still retain their original classified support, so a larger coverage disk alone cannot supply missing AI pixels. This correction establishes the manual result on this photo; it makes no general automatic-detection claim.