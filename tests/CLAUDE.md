# Test traps

- Run UI tests through `HeadlessTestSession.RunAsync`. Passing a `Func<Task>` straight to Avalonia's
  `Dispatch` returns as soon as the test starts, so it passes without checking anything.
- `PanelHost` caches the captured frame. Call `Settle()` after each change, before `FramePixel`.
- The test application has no theme, so ordinary controls have no templates. `DemoWindowTests` adds the
  Fluent theme to the application, before creating the window, and removes it afterwards.
- Pass held buttons as `RawInputModifiers` to `MouseMove` and `MouseDown`, or the move looks like a lost release and
  a second button like a new press.
- To test use from another thread, start a real `Thread`: `Task.Run(…).Result` can run on the waiting UI thread.
- Never use fixed sleeps: run dispatcher jobs until a condition holds, with a time limit.
