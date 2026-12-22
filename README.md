# PulseAudioHelper ₍ᐢ. .ᐢ₎
PulseAudioHelper is a utility mod for Celeste that patches some FMOD methods to work on PulseAudio-based Linux sound systems.

## why
on my Linux system that uses PipeWire/Pulse for audio, the FMOD methods used by the Celeste mod [AudioSplitter](https://github.com/ACherryJam/AudioSplitter) can't handle multiple audio outputs (drivers) for whatever reason. after testing myself, i eliminated the possibility of this being an AudioSplitter bug and, after trying various audio environment hacks to no avail, figured the easiest way to fix this problem would be to implement the broken methods myself.

### why didn't you just make an issue/PR for an important repo
that would take too long (and i've never done that before; it's scary 😭).

## installation
> [!NOTE]
> this currently isn't on GameBanana because of how niche this issue is. i really only made this mod to solve a very specific personal problem, so i can't guarantee that it works on other machines; i don't want to proudly distribute a mod with that level of quality assurance.

if you've understood the note above, you can install it by cloning the repository into your Celeste mods directory and running the following command:
```bash
dotnet publish -c Release
```

## specific problems
the aforementioned methods that don't function properly are show below:
```csharp
FMOD.System.getDriver
FMOD.System.setDriver
FMOD.Studio.System.Initialize
FMOD.System.getDriverInfo
```

- (1) and (2) simply don't appear to do anything.
- (3) gives a single really generic name to new systems, making them hard to work with.
- (4) outputs a bad GUID for the driver.

## credits
this project uses [TerraFX PulseAudio bindings](https://github.com/terrafx/terrafx.interop.pulseaudio) to communicate with the low-level PulseAudio API. without it, i would've had to implement all the structures and P/Invoke methods myself (bleh ew).