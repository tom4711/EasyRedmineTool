using Xunit.Sdk;
using Xunit.v3;
using Avalonia.Headless;
using EasyRedmineTool.Desktop.Tests;
[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
[assembly: Parallelization(Mode = ParallelMode.None)]
