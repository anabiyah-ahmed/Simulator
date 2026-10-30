# Queuing Model Calculator — calculator update

Requires Windows and the .NET 8 SDK. Open QueuingModelCalculator.csproj in Visual Studio, or run from this directory:

```powershell
dotnet run --project QueuingModelCalculator.csproj
```

Run the independent mathematical verification suite (no external test packages):

```powershell
dotnet run --project Verification/Verification.csproj
```

This package contains source only. Existing bin/obj outputs were excluded to avoid launching an outdated executable. Build/run regenerates them.

## Inputs and mathematics

Each arrival/service section has an independent time unit: second, minute, hour. Rate means customers per selected unit; mean means time per customer (time between arrivals for the arrival section). For a unit containing f seconds, mean seconds = entered mean * f, or f / entered rate. All queue calculations use seconds internally. Results can use a separate selected unit; variance converts by the square of the time factor.

- M/M/1: exponential interarrival and service times.
- M/G/1: exponential interarrival times, selectable general service distribution.
- G/G/1: independently selectable general interarrival and service distributions; Kingman's approximation.
- Normal: mean/rate plus time standard deviation; variance = standard deviation squared.
- Gamma: mean/rate plus shape k > 0; scale = mean/k, variance = mean squared/k. Shape is dimensionless; scale uses time units.
- Uniform: nonnegative minimum a and maximum b > a; mean = (a+b)/2 and variance = (b-a)^2/12. Bounds determine the rate, so the basis selector is disabled.

Normal distributions have negative-time support. This calculator uses their moments without clipping or truncation and explicitly labels resulting queue outputs as approximations. Normal with zero standard deviation is accepted as a deterministic limiting case. No random sampling is implemented.

For rho < 1:
- M/M/1: rho = lambda/mu; Lq = rho^2/(1-rho); Wq = Lq/lambda; W = Wq + 1/mu; L = lambda*W.
- M/G/1: rho = lambda*E[S]; E[S^2] = Var(S)+E[S]^2; Wq = lambda*E[S^2]/(2*(1-rho)); Lq = lambda*Wq; W = Wq+E[S]; L = lambda*W. Exact under the standard independent, stationary, single-server FCFS assumptions with nonnegative service times and finite second moment.
- G/G/1: Ca^2 = Var(A)/E[A]^2; Cs^2 = Var(S)/E[S]^2; Wq approximately rho/(1-rho)*(Ca^2+Cs^2)/2*E[S]; remaining measures follow Little's law.

Invalid/nonfinite parameters and unstable systems are rejected. Editing inputs invalidates displayed results. Variance is derived, never entered, and is shown in results for transparency.

## Scope and verification

The application starts at the QueueSim Studio home screen. Two equally sized, aligned rounded blue options follow the supplied sketch. Queuing Model Calculator opens the updated calculator; Simulator is disabled and marked Coming soon. Back to Home (or closing the calculator window) returns to the home screen. Exit closes the application. Reopening the calculator starts with fresh inputs. Calculator inputs scroll as needed. Simulator implementation remains deferred.

The Verification console project compiles the actual production math files and checks known queue examples, distribution moments, rate/mean equivalence, all three time units, exponential reductions, and invalid parameters.

The delivery environment had no .NET SDK or Windows GUI; the C# suite and Windows UI could not be executed there. Run the commands above on Windows for build, executable tests, and visual confirmation. An independent Python calculation cross-check was run during development; it does not replace executing the C# suite.

Manual Windows UI checks: launch to home; open calculator; calculate and change models; Back to Home; reopen calculator; close calculator with X; verify Simulator cannot be activated with mouse or keyboard; Exit; relaunch and close home with X; resize both windows and check scrolling. These interactions require Windows verification.


## Input visibility layout correction

Replaced the nested autosizing input sections with concrete section heights and explicit table row heights. Width-dependent help text wraps within each section, and the containing panel scrolls. Model and results-unit labels now sit above their selectors. Bottom buttons size to fit their captions, including Back to Home.

An optional Windows regression check exercises input bounds across all three models, all distribution options, two window sizes, and three font sizes:

```powershell
dotnet run --project QueuingModelCalculator.csproj -- --verify-layout
```

This opens the calculator temporarily and writes UI-layout-verification.txt next to the built executable, then shows a pass/fail message. It checks control bounds; it does not replace manual checks for appearance and interaction. This Windows check has been added but could not be executed in the delivery environment.


## Parameter notation and display-only results

Arrival labels use E[A], λ and σₐ²; service labels use E[S], μ and σₛ². Normal standard deviation inputs use σₐ or σₛ, and Uniform bounds use a and b. Variance remains a derived result. Gamma inputs and all mathematical formulas are unchanged.

Results headers have a light blue background. Column sorting/reordering and resizing are disabled, cell/header mouse-button clicks are ignored, and selection highlighting is suppressed. Scrolling is retained. Verify on Windows that header clicks do not change row order, results have no blue selected cell, headers stay light blue, and scrollbars/mouse wheel still reveal all rows.
