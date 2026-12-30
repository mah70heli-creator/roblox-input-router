# Roblox Input Router (non-injecting)

A small Windows app that routes a controller to a chosen Roblox window
without injecting any DLL into RobloxPlayerBeta. It uses only public
Windows APIs: window enumeration, XInput, and PostMessage/SendInput.

## Build (auto)
GitHub Actions builds a single-file exe on every push. Download the
artifact from the Actions tab.

## Build (local)
1. Install .NET 8 SDK on Windows.
2. `dotnet build RobloxInputRouter.csproj`
3. Run the produced exe.

## How it works
- Lists windows whose process is `RobloxPlayerBeta`.
- Polls controllers 0-3 with XInput.
- Forwards button presses to assigned windows.
- Two modes: PostMessage (no focus change) and Foreground SendInput (brief focus).

## Honest limitations
Roblox reads input through Raw Input / DirectInput, not window messages.
PostMessage input is often ignored by games. Foreground mode briefly
switches focus, which can flicker and still may not register for all games.

For true simultaneous splitscreen input, injection is typically required,
which I cannot provide and which bypasses Roblox's protections.

Practical alternatives:
- Use Roblox's official multi-instance support and switch focus with a
  hotkey (Alt+Tab or F9 in this app).
- Run each instance on a separate monitor/account and use OS-level focus.
- Use Roblox's controller settings per account.

## Safety
This project does not bypass, hook, or patch Roblox. It only sends
standard Windows messages/input to a window you selected.
