# Running SolarShade

Launch `Deliverable/APPLICATION.exe` or extract the complete `Deliverable.zip` first. Keep `Example`, `Data` and `Debug Data` alongside the executable. SolarShade includes all four segmentation models.

Hover over a study control or focus it and press **F1** to read its explanation. Press **Escape** to dismiss keyboard help. For the full reference, open **Help**. You can keep the guide beside the study while you edit inputs or change workspaces.

## Orientation map

Orientation map is a 3D reference for the sun, panel and phone. Orbit the scene or choose a top or side view. Start with the south-facing 28° example, then select the flat example and rotate the panel or phone top. The arrows drawn on the devices identify their marked tops. Choose **Apply angles to Solar Irradiance** to copy the four numbered angles, including the illustrated phone placement, into the forecast. The example sun stays in the map. Solar Irradiance opens by default and has its own study inputs. The map runs offline in Microsoft Edge WebView2. If that runtime is unavailable, use the browser option in the tab to open the bundled map locally.

## Workflow

The calibration controls show **Calibration Success** in green or **Calibration Failed** in red. Open **Review checkerboard photos** for detections, fit details and the cause of a failed run. A failed run also stamps the sky preview and checkerboard review. **PHOTO REJECTED** in a successful review applies only to the selected checkerboard image. **PROFILE UNUSABLE** on the sky preview means SolarShade could not apply the selected profile to this image. The FOV readout explains why.

1. Open **Images & calibration**. Select checkerboard photos, set inner-corner columns/rows and one square's side in millimetres, then **Calibrate**. The checkerboard review lists detected and failed photos. Scroll or use + and − to inspect the marked corners on each saved preview. Drag to pan and choose **Fit** to see the whole photo. It stays separate from the main study so both windows remain usable. **Review checkerboard photos** reopens it. The library saves native `calibration.yml`, reusable `camera-profile.json`, per-photo `checkerboard-detections.json`/`detections` previews, validation and solver diagnostics in `Debug Data/01-calibration`. A durable copy is retained in `Data/Profiles`; subsequent updates cannot delete the selected profile. Failed calibrations retain their photo feedback under `Data/CalibrationReviews` without publishing a camera profile. The review shows the saved location and can open its diagnostics folder. Older saved profiles can show their existing observed/fitted corner overlays; failed-photo counts from those older runs are unavailable.
2. Use **Choose sky photo…** to select a photograph directly, or select its folder and active photo. Choose a segmentation model, or use **Import mask…** for a same-size mask image without AI. The physical lens setup and oriented image dimensions must match calibration. **Load camera profile…** selects `camera-profile.json`, which includes the camera parameters and validated incident-angle coverage. Calibrate saves this reusable file in `Data/Profiles`. For a native OmniCalib YAML calibration, select its matching `camera-profile.json`; fitted coverage is provisional. Existing saved YAML selections remain supported with their saved coverage.
3. Click **Generate mask** for the selected sky photo. Inspect or edit the same mask in either tab. In **Solar Irradiance**, set the panel and phone angles, site, elevation and study time zone. The editable example defaults are not GPS measurements.
4. Use **Data source** to choose a service or a local file. For a service, choose NASA POWER or Open-Meteo ERA5 and enter start and end dates. For a file, use **Download template…** for an editable example and **Upload weather file…** to open your XLSX or CSV. Its timestamps set the study period, including partial days. Click **Update results** when the inputs are ready.
5. Adjust inputs freely, then click **Update results** again. The app reuses matching weather, masks, solar geometry and visibility work and rereads changed imports. **Download weather again & update** bypasses the provider weather cache while reusing unchanged camera and mask work. It is unavailable for imported files; use **Update results** to reread those. Open **Study details** beneath the graph for the last result's weather source, dataset timestamp, model, sky coverage and run information. Legacy imports record their read time, which is not a remote weather retrieval timestamp.
6. **Export data** becomes available after a complete shaded calculation for the current inputs. Select the data columns, choose a destination folder and confirm with **Export data**. The app creates a new scenario folder containing **irradiance.xlsx** and an integrity receipt (`export.json`).

The workbook always includes the source timestamp for every study interval. Choose **Include source interval start and end** to compare providers by the beginning of the same physical hour. These columns retain the original interval and UTC offset even where the study clips its first or last hour. The default selection includes unshaded direct and diffuse panel irradiance, their shading factors, and final shaded total irradiance. Select any combination of panel columns and horizontal weather columns. **Source GHI** exports the original global horizontal irradiance supplied with the weather interval, including when it differs from the sum of the components. **Direct horizontal** and **Diffuse horizontal** export the saved weather components. Older studies or imports containing only the components show Source GHI as unavailable. Missing individual GHI values remain blank. For a new NASA POWER or Open-Meteo download with GHI, use **Download weather again & update**. The **Weather source** worksheet records the source, units, native cadence and timestamp convention when weather data is included. Irradiance is in W/m². The diffuse header identifies **Isotropic** or **Hay–Davies** from the completed calculation. Factors are shaded ÷ unshaded irradiance (1 = open, 0 = blocked), with blank cells when the corresponding unshaded component is zero. The Hay–Davies diffuse factor includes both isotropic and circumsolar shading. Timestamps retain their source labels and UTC offsets; the workbook metadata records the time zone, timestamp convention and study period. Export preserves the original interval cadence and numeric precision without recalculation or graph filtering.

The bottom-left indicator gives the calculation state in text and color. **Red** marks invalid inputs or a failed update. **Amber** marks a required, running or stopped update. **Teal** marks a complete, current result. Invalid or missing inputs disable Update. A processing failure can be retried. Stop cancels publication, although active native work may need to finish before another update can start. An edit made during processing supersedes that result.

Typing a relevant new value immediately disables export, even before leaving the field. Previous graphs and summaries are dimmed and labeled when stale. Graph navigation, overlay visibility and future checkerboard setup do not invalidate calculated results. Changes in the automatic Windows time zone require another explicit update.

Edits remove affected diagnostic files and hide stale previews. Camera rotation preserves the mask and numerical solar positions but removes orientation, sun-path and shading files. Panel edits preserve camera previews and upstream files. Repeated edits do not regenerate diagnostics. Choosing a different mask shows its preview immediately and leaves the calculation at **Update required** until you choose **Update results**. Choosing a different photo starts a new working study. Selected source files are monitored and their contents rechecked on activation, Update and Export. Replacing a file under the same name cannot silently retain current results. If Excel holds an affected workbook open, close it and retry Update.

Debug Data holds one current set, including the full scientific diagnostics. Explicit exports are separate snapshots that later updates do not overwrite. Export validates source contents and artifact hashes before reading the saved result and before publication. A missing or locked file, a changed input, or workbook write failure produces an error; any remaining interrupted temporary folder is clearly named `.solarshade-export-*.partial` and is never reported as complete. Close the affected file and retry. The developer diagnostic snapshot API still supports copying the full debug set and its one-page PDF; the Export data dialog currently offers the irradiance workbook only.

Both curves show irradiance received by the selected panel before/after obstruction shading, in W/m². Summary cards integrate the actual represented durations in kWh/m². Electrical PV power, ground reflection and rear-side irradiance are outside this calculation.

The input list contains **Images & calibration**, **Camera pose**, **Site location**, **Weather data** and **Panel installation**. The **Calculation** block at bottom left keeps the update status, **Update results**, **Stop** and **Download weather again & update** in reach while you scroll.

## PV Autonomy

On small displays, workspace scrollbars keep graphs, photo previews and controls reachable. The input list and daily consumption list also have their own scrollbars. Moving keyboard focus to an input brings it into view.

The application has two independent tabs: **Solar Irradiance** and **PV Autonomy**. Complete an explicit irradiance update first. The PV tab unlocks only for a current, complete shaded dataset covering the study period. If source inputs or files change, PV evaluation/export is blocked until the source is updated. A previously accepted PV result can return when the exact irradiance source and PV settings match; other combinations require **Evaluate system**.

In PV Autonomy, enter the 24 hourly consumption values on the left in **Wh per nominal hour**. The profile repeats by study-local hour; DST days can contain 23 or 25 actual hours. Paste exactly 24 tab/newline-separated values or fill every slot with a constant. Blank/invalid inputs remain visible and block calculation. **Example system** deliberately loads illustrative values; it does not calculate.

Enter panel area (m²), panel efficiency (%), conversion efficiency (%), battery capacity (Wh) and initial charge (%). Initial charge applies at the start of the entire study. The existing backend computes the full interval; navigation does not reset charge. Battery charging/discharging is ideal, all supplied capacity is accessible, and the model omits power limits, ageing and temperature effects.

Click **Evaluate system**. The shared chart shows load demand and available PV energy on the same Wh axis, with end-of-hour battery charge on the fixed 0–100% axis. Available PV is after panel/conversion efficiencies and before curtailment. Red marks identify intervals containing unmet load, even when their end charge recovered. Hover or open **Hourly values** for explicit interval bounds, offsets, partial-hour flags and values. **Model & totals** shows full energy totals, assumptions and the first shortfall interval. “No unmet load during this study” does not guarantee supply in unseen weather.

**Export PV results** copies verified CSV, JSON and XLSX files plus a scoped manifest to a new scenario folder. JSON includes the full irradiance input, system settings and substeps. Irradiance and PV exports remain independent. PV settings persist in `Data/pv-settings.json`; a matching accepted PV result can also be restored from `Data/AcceptedResults`. Optional managed outputs occupy `Debug Data/07-battery` under the same storage lease as irradiance; altering them blocks PV export without damaging the irradiance study.

## Phone and panel angles

Choose a physical top edge on the panel. On the phone, use the lens end that corresponds to the top of the oriented photograph. Imagine the device lying flat, lens or panel front pointing up. **Top heading** is the compass bearing from the center toward that edge, clockwise from true north. North is 0°, east 90°, south 180° and west 270°. Set the **tilt from horizontal** by raising that edge. At 90° the marked edge is directly above the center in the illustrated placement. The heading still records which way the top points when you lower the device flat.

Boitier’s convention defines **panel front azimuth** and **lens azimuth** using the horizontal projection of the outward panel normal and lens axis. Their zero is geographic south, increasing clockwise to west +90°, north ±180° and east −90°. Hover over **Panel top heading** or **Phone top heading**, or focus the input and press **F1**, to see the corresponding azimuth. Open **Orientation map** to explore the angles. A flat device has a top heading and an undefined facing azimuth.

| Physical placement with phone and panel tops aligned | Top heading on both devices | Tilt | Panel front and lens azimuth |
| --- | --- | --- | --- |
| Both lie flat with tops east | 90° (E) | 0° | Undefined |
| Raise those east edges | 90° (E) | 28° | +90° (W) |
| Both face south with tops uphill | 0° (N) | 28° | 0° (S) |
| Both face east with tops uphill | 270° (W) | 28° | −90° (E) |

**Copy panel pose to phone** aligns the two top headings and tilts once, including when the panel is flat. Subsequent edits are independent. Turning a flat panel rotates its physical edges. Turning a flat phone also rotates the photograph relative to the compass and sun path. With north at image top in an upward-looking photograph, east appears on the left. Solar azimuth uses true north as zero.

Existing studies retain their stored camera and panel geometry. An older flat panel's initial top heading comes from its saved panel bearing. If that edge was never recorded in the field, choose the heading that matches the installation. A tilted phone can have its lens end uphill and still be rolled sideways. **Saved camera roll** identifies that third angle. **Use two-angle pose** keeps the lens direction and tilt and rotates image top directly uphill, as illustrated in Orientation map. Use this only if it matches the photograph.

For the LAAS Site 2 example, a panel tilted 6.8° with a front azimuth of −26° has a top heading of 334°. The flat phone’s assumed north image top corresponds to a separate phone top heading of 0°.

## Sky grid on the photo

**Show sky grid** marks the fitted lens center with a cyan cross. Cyan rings measure angles away from the lens axis in 30° steps. The green outline marks the edge used for the study. Dotted magenta N–S and E–W lines trace the geographic meridians. Their crossing at the zenith dot shows straight overhead. Tilting the phone moves this crossing away from the lens center. Hover over **Show sky grid** for the fitted center in the original photo’s pixel coordinates.

Expand the sky photo to inspect the compass. Scroll over a feature to zoom around it, drag the magnified image to pan, and choose **Fit** to see the whole photograph. The green outline and the compass move with the image.

The green circle is centered on the fitted lens center. Its full field of view is twice the angle from the lens axis to the circle. The photo border clips the visible line. Missing image or mask coverage contributes zero to the primary irradiance estimate.

The preview depends on image geometry, effective calibration, heading, tilt and roll. Relevant edits clear stale markers; Update results generates their replacement. During an update the preview is available before irradiance retrieval. Weather, dates, time zone, panel settings and the visibility toggle do not regenerate its geometry. It cannot establish whether the entered camera heading matches the real photograph.

At the default upward pose with zero roll and image top facing North, the shared projection places N at the top, E on the left, S at the bottom and W on the right. A roll rotates this arrangement; it does not mirror it. No independent E/W swap is applied to the compass.

`02-orientation` contains the exact transparent overlay PNG, a compact marker-coordinate XLSX and metadata generated by the library. Missing calibration or image leaves the overlay unavailable. The source photograph and segmentation mask are not modified.

SolarShade proposes one edge from the selected mask. It looks for a band that stays at least 95% black through 180° full FOV. Open **Refine edge…** to see the proposal, zoom the photo or mask, and adjust the circle with the slider or angle entry. Choose **Use edge for shading** and then **Update results**. The same edge is used for the grid, sun path and irradiance. The slider goes up to 270° where the lens fit supports an outward projection. [See the example and field trials](../../docs/MASK_EDGE_EXPERIMENT.md).

The **Photo coverage disk** inputs in **Refine edge** adjust center X, center Y and radius in oriented image pixels, independently of the fitted optical center and angular FOV. Pixel (0, 0) is the top-left pixel. Orange dashes show photo coverage; green shows the optical limit. Fit the scene-to-housing rim, choose **Use edge for shading**, then **Update results**. The saved geometry survives reopening this photo and clears when a different photo is chosen or replaces it. **Use automatic disk** restores the original disk rule. An expanded AI disk cannot recover pixels outside its classified crop; those directions remain unknown.

For the original Pélican fixture, the independently traced rim is center (1551.38, 1956.29), radius 1182.63 pixels at unchanged 180° optical FOV. This manual correction recovers its western daylight path. It does not establish automatic detection accuracy on other photos.

## Sun-path preview

**Show sun path** places semi-transparent yellow daily tracks over the black-and-white mask for the studied period. It uses the same solar positions, camera pose and calibrated projection as shading. Tracks also appear over obstructions so you can assess the alignment. Positions outside the calibrated view are omitted, and unrelated day/night segments are never joined.

The toggle changes only visibility. Panel and diffuse-model edits reuse the overlay; camera pose, calibration, image geometry and solar timeline changes update it. Invalid camera/site/date entries hide the previous overlay until corrected. A compatible calibration and sky photo are required.

The library saves the transparent PNG, compact projected-vertex XLSX and metadata in `04-solar-positions`. The binary mask remains unchanged. Full-year 3000 × 4000 overlay generation was benchmarked below one second using prepared solar geometry for both hourly and 15-minute sources; see `docs/SUN_PATH_OVERLAY.md` for measurement scope and results.

## Source intervals and imports

The irradiance dataset owns the time series. Hourly source means produce hourly result intervals; 15-minute means produce 15-minute results. Explicit variable durations are supported by the prepared pipeline. Missing rows remain missing and requested coverage gaps fail visibly. The pipeline does not fill, interpolate or resample weather data. Its internal solar samples are numerical integration points, not additional irradiance observations.

For a flat panel and a complete source hour, compare **Direct on panel (W/m²)** before shading to NASA POWER **ALLSKY_SFC_SW_DIRH** (direct horizontal). Compare diffuse to **ALLSKY_SFC_SW_DIFF**. **Source GHI** preserves **ALLSKY_SFC_SW_DWN** separately. Match the source interval and UTC offset when comparing downloads.

The current NASA POWER and Open-Meteo endpoints used by the application request hourly means. The returned result declares its native cadence and label convention. The application does not infer a finer provider resolution from the solar integration setting.

A legacy XLSX first worksheet or CSV needs a header followed by timestamp, direct horizontal irradiance (BHI), and diffuse horizontal irradiance (DHI), in W/m². Choose **Interval length (min)** and whether labels describe the start, end or centre of each interval. These explicit fallback settings apply only when the file lacks native interval metadata. A native exported irradiance workbook carries stable interval IDs, source/selected bounds, label convention, value kind, cadence, units and provenance; preserve those columns. Recorded location metadata must agree with the selected solar site.

Only nonnegative interval-mean BHI/DHI are accepted. Do not substitute DNI, panel/shaded outputs or accumulated energy. Formula cells must be exported as materialized values. CSV supports comma/semicolon separators and decimal-point numbers. ISO timestamps with offsets retain their exact instants. For legacy files, Excel dates and DD.MM.YYYY HH:mm[:ss] use the selected time zone; ambiguous/missing daylight-saving times require an explicit offset. Native interval metadata requires offset-qualified instants.

An import spans its first interval start through its final interval end. Gaps inside the file are reported. Native workbooks retain their explicit selected bounds, including partial intervals. Data services cover the selected local calendar days, including the entire end day. A provider interval that crosses a date boundary retains its source bounds for DNI inference and its clipped bounds for energy.

## Time zone and chart

**Use Windows time zone** follows Windows at startup and when its setting changes. Turn it off to choose a named region or fixed UTC offset. Named regions follow historical daylight saving; fixed offsets remain constant. Loading the example preserves this preference.

The chart holds each interval mean over its actual start/end bounds, including the final interval. Zoom, pan, day view and component selection change presentation only. Hover shows the represented interval and returned component values. The date/time axis uses elapsed time, preserving 23/25-hour daylight-saving days. Workbook source timestamps retain their original labels/offsets; the chart uses the selected display zone.

## Automatic Debug Data

### Editing and choosing a sky mask

Choosing a different sky photo clears generated masks and stored irradiance/PV results. Saved imports and hand-edited variants remain bound to the photo content, together with their immutable source masks. Reopen the same photo to recover its remembered selection in **Mask for calculation**, or choose another saved variant there. A different photo with the same filename does not inherit the edit. Recovery shows the saved pixels and requires **Update results** before calculation results can be used. Your original files, reusable camera profile and exports remain available.

**Import mask…** accepts a decodable image matching the oriented sky photo’s width and height. On the full raster, grayscale values 128–255 mean open sky and 0–127 mean obstruction. Color is converted to brightness and alpha is ignored. Choose the opposite polarity for masks with dark sky. The imported copy can be selected, edited and used for shading.

After importing a mask, or after **Update results** has produced an AI mask, inspect the mask with the same zoom, pan, **Fit** and **Expand** controls as the sky photo. The sun path stays aligned with the binary pixels as you zoom. Click **Edit mask** at the top right of the mask preview to paint. Choose **Black · obstruction** or **White · open sky**, set the brush diameter in original-image pixels, and use mask opacity to see through to the photograph. You can paint anywhere in the rectangular photo, including beyond the green FOV guide and the edge of the detected lens disk. Those strokes survive saving, reopening and exporting. The guides stay separate from the binary mask. Shading uses only observed directions within the study edge and lens disk. Use the zoom slider or wheel, **Fit image**, right-drag pan, undo/redo and Reset while editing.

The calibration and photo boundaries determine which rays are observed. At the outline itself, a valid ray can land between pixels, so shading interpolates the neighboring values from the saved mask.

To save a standalone copy, select the saved variant and choose **Export mask PNG** beside **Import mask**. The export copies the full original-size binary PNG: white (255) is open sky and black (0) is obstruction. It works before **Update results** and does not calculate or generate a mask. Use **Save as new mask** in the editor first; unsaved brush strokes are not exported. Export to your own folder outside managed Data/Debug Data. Reimport the PNG on its matching photo with white as sky to use the same binary pixels. Keep the application Data folder when moving or backing up saved variants.

Select a mask and choose **Remove mask** to delete that version. The selector clears and the preview shows a red **NO MASK** stamp. Select another saved mask to see its preview, then click **Update results** to calculate with it. Updating with the selector empty uses the original AI mask, regenerating it if necessary. The empty selection and any pending mask change survive reopening the app.

**Save as new mask** creates a named, immutable variant. **Cancel** leaves the current calculation unchanged. The **Mask for calculation** dropdown below the preview selects the AI mask, an imported mask or a compatible saved edit. The active photo remembers its last selection across restarts. An imported mask can be edited immediately, without an AI ancestor. `Data/Masks/<photo-hash>/Imported` retains normalized imported source pixels; `Data/Masks/<photo-hash>/AI` retains original AI source pixels even if ordinary compute caches are cleaned. Saved variants and their labels are under `Data/Masks/<photo-hash>`. A new selection needs **Update results**. The update can reuse verified matching calculation stages; it does not silently revive results when a photo or mask is selected. Matching PV results remain subject to the current irradiance result.

`02-sky-mask/mask-provenance.json` identifies the active mask as AI, imported or edited, its source ancestor hash, optional variant/parent IDs and active pixel hash. Imported lineage also records the original filename and file hash, explicit inversion and normalized source hash; it has no AI ancestor. Scenario exports include that file and the exact selected `sky-mask.png`. `Data/AcceptedResults` retains hash-verified complete studies and shared artifact blobs so the active photo’s mask variants and study settings can be restored after a restart. Keep both `Data/Masks` and `Data/AcceptedResults` when moving or backing up the portable application. **Clear studies** in the main toolbar shows disk usage and asks for confirmation before deleting saved study results. The current result and saved masks stay available.

There is one current dataset directly under `Debug Data`, with the stage folders below and one `run.json`. Changing the sky photo clears the previous calculation’s diagnostic files, including the weather and panel tables. For the same photo, Update replaces only invalid artifacts; unchanged files retain their bytes and modification times. Orientation is prepared within the explicit calculation. Calibrate publishes into `01-calibration` and saves durable copies under `Data/Profiles`. No Export click is needed to save diagnostics.

Edits invalidate affected current files. Selected inputs under managed diagnostics are copied to `Data/Inputs` and their saved paths updated before an update. Historical run folders are retained during normal startup, editing and calculation; explicit maintenance can clean verified old runs while preserving read-only, inaccessible or unrecognized content. Keep Data with the application: it includes durable calibration/input files as well as disposable caches.

Updates prepare files in the bounded sibling `Debug Data.staging` directory and remove it when finished. A held `Debug Data.lock` file prevents concurrent instances from changing the same dataset; a lock file left on disk after exit is normal. Close the other application instance if this dataset is already in use. A stopped or interrupted update remains incomplete and can be retried. Close locked diagnostic workbooks before retrying a failed write.

| Stage folder | Actual library output |
|---|---|
| `01-calibration` | `calibration.yml`, `camera-profile.json`; calibration-only runs also include observations, solution, solver diagnostics, validation and existing debug overlays/CSVs. |
| `02-sky-mask` | Exact black-and-white `sky-mask.png`, `mask-details.json` and `mask-provenance.json`. |
| `02-orientation` | `cardinal-directions-overlay.png`, `cardinal-directions.xlsx` and `cardinal-directions-details.json`, generated by the shading library for the original-photo preview. |
| `03-irradiance` | `horizontal-irradiance.xlsx`, the complete returned/imported dataset with authoritative interval metadata before selection. |
| `04-solar-positions` | `solar-positions.xlsx`, one position at each selected source label, plus `solar-integration-samples*.xlsx` for full-source and clipped integration geometry. |
| `05-transposition` | `panel-unshaded.xlsx`, with main interval results and component-integration sheets, split into additional sheets when needed. |
| `06-shading` | `panel-shaded.xlsx`, `shading-correction-factors.xlsx`, `shading-visibility*.xlsx`, and `panel-results.json` containing interval results and summaries. |

Native calibration and masking use YAML/PNG; generic flattened calibration/mask workbooks are no longer the normal output. Solar and shading detail files may have numbered parts; inspect all parts. Transmission means shaded/unshaded: 1 is unchanged, 0 fully blocked, and a blank means an undefined zero-baseline ratio. The main shaded result treats unobserved sky as blocked; the upper bound is retained in the results.

`run.json` records settings, input fingerprints, software/library versions, stage origins, artifact hashes, update identity and the last successful calculation time. Status can be Running, Complete, Partial, Stale, Cancelled, Failed or Interrupted. Unavailable stages are Skipped. Calibration/orientation alone produce a Partial dataset. A required write failure prevents completion; valid independent files remain available when later work fails. Old result objects cannot export a newer dataset just because it uses the same path.

Low-level scalar/per-pixel functions remain in memory. Library stage wrappers/exporters own the scientific file schemas and write the returned values. The frontend sequences those operations and records their artifacts. Export data assembles the selected columns from the verified saved panel result and horizontal weather data without recalculation. The diagnostic snapshot API copies completed artifacts unchanged.

## Library architecture

Scientific code is in the existing libraries, documented in [APPLICATION_ARCHITECTURE.md](../../docs/APPLICATION_ARCHITECTURE.md). `ApplicationFrontend` has no `PanelEngine`, DNI inference, sky integration, shading formula, energy/loss derivation or scientific workbook writer.

The transposition library uses constant daylight DNI inferred over the whole source interval and constant source DHI; only selected bounds contribute to requested-period results. Its Hay–Davies/isotropic decomposition supplies separate components for correction. Receiver-plane visibility applies at each solar substep before temporal averaging. No new Perez obstruction model is introduced.

A compatible library change needs no frontend source rewrite. The self-contained executable must still be rebuilt/published to include changed library code. This is not hot swapping embedded DLLs.

## Example and portable files

- `Example/Calib Images`: twelve original checkerboard photographs and saved calibration YAML.
- `Example/Sky Photo`: demonstration sky photograph.
- `Example/Irradiance/horizontal-irradiance.xlsx`: original buffered hourly Open-Meteo input workbook.
- `Example/Debug Data/reference-run`: fixed native library outputs from the verified example run, with its own `run.json`.
- `Example/settings.json`: executable-relative input paths and the **South-facing · 28°** illustration from Orientation map. Phone and panel both have tilt 28° and top heading 0° (true north). Their outward axes point south with azimuth 0°. First launch and **Load example** load the inputs without calculating; click **Update results** when ready.
- `Data`: settings, durable Profiles/Inputs/Masks, accepted-result vault, weather/current-value caches and extracted model weights.
- Top-level `Debug Data`: the one current set of published diagnostic files.

The example settings illustrate a workflow; they do not establish the true site/pose of the photograph. Read the reference run's settings and results for its exact parameters and totals. Source input data is separate from calculated Debug Data. The bundled reference output is fixed; user updates affect only the top-level current dataset.

Use a writable extracted folder. Package-relative input/profile settings continue to work when the entire folder is moved; external personal input files do not move automatically. Keep Data/Profiles and Data/Inputs when moving or backing up the application. Only the selected model is extracted into `Data/models-v1` on first use. Native DLLs use the .NET bundle extraction cache. `Packaging/Publish.ps1` records package files/sizes/hashes in `artifacts/application-package.json` and creates clean example settings for the ZIP.

## Build and verify

```powershell
dotnet restore src/ApplicationFrontend/Tests/ApplicationFrontend.Tests.csproj --configfile src/ApplicationFrontend/NuGet.Config -p:NuGetAudit=false
dotnet test SolarShade.sln -c Release --no-restore
./src/ApplicationFrontend/Packaging/Publish.ps1
./Deliverable/APPLICATION.exe --smoke-test artifacts/application-validation/new-run
```

Use the executable location returned by the publish script if a different output folder was selected. Native packaging inputs are under `Packaging/Native`; `BundleModels=true` embeds the existing model files during publication.

Library tests cover independent calibration/solar/transposition references, native artifact round trips, hourly/15-minute/variable intervals, clipping/gaps, mask/receiver extremes and cancellation. Frontend tests verify direct-library agreement, returned summary binding, cache reuse/invalidation, stage manifests and failed output handling. Packaged smoke tests additionally exercise the actual WPF window, real inference/calibration, manual updates, Stop/retry, byte-identical exports with one-page PDFs, calibration, restart and panel edits. Historical pre-rewrite counts/timings are not evidence for the new package; use the current test/smoke artifacts recorded at delivery.

Optional test variables: `SOLARSHADE_FORCE_CPU=1`, `SOLARSHADE_CALIBRATION_IMAGES=<directory>`, `SOLARSHADE_TEST_LIVE=1`, `SOLARSHADE_DATA_DIR`, and `SOLARSHADE_DEBUG_DIR`. `--portable-smoke-test <output>` uses settings next to its executable and should run on an isolated extracted package.

The existing calibration solver and model inference do not interrupt mid-native-call. Cancellation is checked around those calls and during artifact publication. Scientific field accuracy and clean older-PC compatibility require independent validation beyond these software checks.
