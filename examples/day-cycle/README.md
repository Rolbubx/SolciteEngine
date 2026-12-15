# Day cycle (Animation project)

A `Sequenceur.cs` that builds a small scene (hills, lake, grass, PBR spheres, a lamp, pines) and runs the physical sky
through a whole day: 144 frames, one every 10 minutes (frame 1 = 00:00, frame 144 = 23:50).

Not yet tested end to end: check one frame first.

```bash
dotnet run --project SolciteEngine -c Editor -- --editor --new-project . Day --animation
cp examples/day-cycle/Sequenceur.cs Project-Day/assets/Scripts/Sequenceur.cs

# one test frame (SOL_HOUR = hour of the day, only read by this script)
SOL_HOUR=12 dotnet run --project SolciteEngine -c Editor -- --editor --project Project-Day --render \
  --render-size 1280x720 --render-fps 1 --render-seconds 1 --render-samples 4

# the whole day: 6 s x 24 fps = 144 frames
dotnet run --project SolciteEngine -c Editor -- --editor --project Project-Day --render \
  --render-size 1920x1080 --render-fps 24 --render-seconds 6 --render-samples 8

# stills for a slider
mkdir frames && ffmpeg -i Project-Day/renders/render.mp4 -q:v 2 frames/%03d.jpg
```
