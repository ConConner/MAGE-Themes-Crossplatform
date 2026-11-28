using Xunit;

// The headless tests share process wide state (the static ROM / Version, Ui.Services, Settings, FormMain.Instance, the open windows) and
// `HeadlessTestHelper.Pump()` runs dispatcher jobs, which lets another test that xUnit queued in parallel run *inside* a running test.
// With the number of ROM based tests of the window ports that made the full run hang / fail randomly -> run the assembly sequentially (~30 s).
[assembly: CollectionBehavior(DisableTestParallelization = true)]
