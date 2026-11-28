# SolarShade agent guide

The user's test copy is `Deliverable/APPLICATION.exe`. The sharing copy is `Deliverable.zip` at the repository root. A change is complete when it is merged into `main` and the user can open the test copy and see the requested behavior.

## One pull request per requested change

1. Check the working tree and preserve the user's local work. Pull the latest `origin/main` with a fast-forward and start a separate `codex/` branch for each independently requested change.
2. Implement the change and exercise it through the same controls or entry point the user uses. Cover the reported failure and relevant recovery cases. Use the Release commands below to run the full solution tests.
3. Push the branch and open a pull request targeting `main`. Review the complete diff against the request, record what was tested in the PR, and resolve findings. If the branch changes, push the fixes, retest and review the updated diff.
4. Merge the reviewed, passing PR into `main`. Pull the merged commit locally and verify it matches `origin/main`. Start the next independent change from that updated base.

```powershell
dotnet restore SolarShade.sln --configfile src/ApplicationFrontend/NuGet.Config
dotnet build SolarShade.sln -c Release --no-restore
dotnet test SolarShade.sln -c Release --no-build --no-restore
```

## Deliver and verify the Windows application

- Publish the merged source from the repository root with `./src/ApplicationFrontend/Packaging/Publish.ps1`. Its default destination updates both the installed executable and the clean sharing ZIP. Preserve existing study data and settings in `Deliverable`.
- If an open SolarShade test session blocks compilation or replacement, the user authorizes closing it without asking. Identify the process by its **full executable path** against the file being rebuilt or replaced. Request a normal window close first. If it still holds the file, recheck the process ID and path, stop that specific process, wait for it to exit, and retry the blocked step.
- Check the installed executable's product version and commit. Extract the sharing ZIP to a fresh folder, compare its executable hash with the installed one, and run `APPLICATION.exe --portable-smoke-test "<output folder>"` from the extracted copy. Verify a successful exit and `Passed` in `smoke-result.json`. Check the requested behavior in the delivered build.
- Report the merged PR, checks performed, and a link to the installed executable. Remove temporary build and test copies created for the task.

See the [running and packaging instructions](src/ApplicationFrontend/RUNNING.md) for setup, model files, and test options.
