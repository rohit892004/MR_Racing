# Room Racer

Draw a race track over a real floor, boxes and ramps, and drive a toy car on it with an Xbox controller. With a story in five chapters, free driving, music, sounds and effects. Works on Quest, or with mouse and keyboard in the Unity Editor.

Needs Unity 6 (6000.0 or newer) and URP. The Quest part also needs the Meta XR All-in-One SDK, version 210 or newer.

## Try it without a headset

1. Click **Room Racer > Open Test Room**. The first time, this makes the settings, materials, prefabs and scene.
2. Press **Play**.
3. Click on the floor to add points, or press **L** for a finished track.

| Mouse and keyboard | Quest, right controller | What it does |
| --- | --- | --- |
| Left click | Trigger | Add a point |
| Click near the first ball | Trigger near the first ball | Close the loop |
| Drag a ball | Hold the trigger on a ball | Move that point |
| Z or Backspace | B | Undo |
| C | Hold B for 1 second | Clear everything |
| Right mouse + W A S D Q E | | Look and move |

Red road means a car can't drive there: too steep, too tight a bend, too low to pass under, or something is in the way.

Where the road meets another part of itself at the same height, the two merge into one joint. Point at the road, and the new point goes to the middle of it.

The road climbs over anything up to 20 cm high by itself. For something taller, put points on top of it or go around.

## Add your car

1. Click your car model in the Project window. Its wheels have to be separate parts, with "wheel" or "tire" in their names.
2. Open the test room or the Quest scene.
3. Click **Room Racer > Add Car From Selected Model**.

This makes a toy of 42 cm from the model, with new materials, and puts it in the scene. Your model file is not changed. The car appears at the start as soon as there is a track.

In the other scene, click the same menu item again without selecting a model. It adds the same car.

| Xbox controller | Keyboard, test room | Left Quest controller | What it does |
| --- | --- | --- | --- |
| Right trigger | Up arrow | Trigger | Go. Press halfway for half speed |
| Left trigger | Down arrow | Grip | Brake, then drive backwards |
| Left stick | Left and right arrows | Stick | Steer |
| A | Space | Y | Boost |
| B or RB | Right Shift | | Handbrake |
| Y | R | X | Back on the track |

In the test room, **F** makes the camera follow the car, and **T** lets the car drive itself.

## Add the game

1. Open the test room or the Quest scene, with your car in it.
2. Click **Room Racer > Add The Game**. Do the same in the other scene.
3. Press **Play**, or build it for your Quest.

A new Quest scene or test room gets the game by itself when your car is already there.

**The story.** Mira tests cars. Her new engine made her as small as a toy, and now she is in your room. You draw the roads and drive her home.

| Chapter | What to do |
| --- | --- |
| 1. Hello, Giant | Drive the laps |
| 2. Loose Sparks | Catch every spark before the battery is empty |
| 3. Echo | Win against a car that copies you |
| 4. Lights Out | The real room goes dark. Every gate gives you a few more seconds |
| 5. The Way Home | Win at night, then drive through the portal |

Each chapter gives up to three stars: one for the finish, one for never needing to be put back, one for being fast. After every try that you lose, the next one is a bit easier. In **Free drive** you race against your own best lap, and you can change the road while you drive.

| Xbox controller | Quest controllers | Keyboard | Menus |
| --- | --- | --- | --- |
| A | Right A or trigger | Enter | Choose |
| B | Right B | Esc | Back, or skip what Mira says |
| Stick or D-pad | Right stick | Arrows | Up and down |
| Menu | Left menu button | Tab | Pause |

Sparks and gates fill the boost. The bar above the car shows how much there is.

**Driving help** steers along a little and slows down for bends. Switch it off in the main menu or the pause menu. When the car leaves the road in a race, it goes back by itself after two seconds.

The game remembers your stars and best laps, and the road you drew in each scanned room.

## Put it on your Quest

1. Click **Room Racer > Open Quest Scene**. The first time, this makes a scene with Meta's camera rig, passthrough, your scanned room and the track builder. It also turns on passthrough and room data for the app.
2. Fix what **Window > Meta > Tools > Project Setup Tool** lists.
3. On the headset, scan the room with Space Setup, with your boxes and ramps already in place. You can skip this: see below.
4. Connect the headset with a USB cable and click **File > Build And Run**.
5. In the headset, allow the app to use your room data.
6. Pair the Xbox controller in the headset: **Settings > Devices > Gamepad > Bluetooth settings**. In that same menu, keep **Use the gaze cursor** off.

On Quest 3 and 3S everything in the scan is solid, so a track can go over a box or under a table. Older headsets don't scan a mesh, so there the furniture you marked in Space Setup is solid as plain blocks.

Quest 3 and 3S also see the real room live, with their depth sensors:

- The pointer finds a table that isn't in the scan, so you can put points on it.
- In a room without a scan, the game measures how high the floor is. It may ask you to look at the floor first.

Everything else needs the scan: only then does the road climb over boxes by itself between your points, go behind real furniture, and come back the next time you play. Scan the room again after you move a box or a ramp.

## Folders

| Folder | What is inside |
| --- | --- |
| Track | The track builder. Knows nothing about Quest or the mouse |
| Car | The car, its physics and the Xbox controller |
| Game | The story, races, menus, effects and sounds |
| Quest | Controller input, the scanned room and the live view. Only compiled when Meta's SDK is in the project |
| TestRoom | Mouse input and the practice room |
| Editor | The Room Racer menu |
| Shaders | The road, the lights and effects, and the invisible room that hides them |
| Sounds, Voice | Every sound, the music, and what Mira says |
| Tests | Run them in Window > General > Test Runner |

Inside Track, each script has one job:

    TrackInput    what the player points at and presses
    TrackBuilder  decides what a press does
    TrackLayout   the points
    TrackPath     turns the points into a road
    TrackView     draws the road and makes it solid

Inside Car:

    CarInput      what a device asks for: gas, brake, steer
    CarDriver     hands that to the car
    Car           engine, brakes and steering
    Wheel         one wheel: spring and tyre
    CarOnTrack    puts the car at the start, and back when it falls off
    CarView       turns the wheels you see, and the brake lights
    CarShadow     the soft shadow on the ground

Inside Game:

    Flow/Game       the whole game from top to bottom, as steps
    Story           the chapters and what is said
    Race            laps, gates, sparks, boost, Echo and the portal
    Effects         smoke, flames, skid marks, night and headlights
    Signs           the cards, the score above the car and the letters
    Sound           engine, music and everything you hear
    Look            colours and shapes

## Change how it looks and feels

- **Settings/Story**: every word, every chapter, the goals and how fast Echo is.
- **Settings/GameLook**: the colours of the game and how dark the night gets.
- **Settings/SoundBook**: which file plays for which sound, and how loud. Drop in your own.
- **Settings/TrackSettings**: width, ramp rounding, limits for red road. You can change it while playing.
- **Settings/CarSettings**: speed, boost, brakes, steering, grip, suspension. You can change it while playing.
- **Materials/Track**: colours, edge width, arrow size, spacing and speed.
- **Materials/Car**: the paint, glass and lights of the car.

## Use it from your own scripts

    TrackSample here = builder.Path.Evaluate(metresFromStart);  // position, direction and bend
    builder.TrackChanged += OnTrackChanged;                     // the road was edited
    car.Speed, car.IsOnRoad, car.Wheels[0].Slip                 // for sound, smoke and a speedometer
    racer.Place                                                 // metres along the track, for laps
    racer.PutBack(0f);                                          // back to the start line

To save a track, store `builder.Layout.Points` and `builder.Layout.IsClosed`. To load it, pass them to `builder.Layout.Set`.

## Where things come from

- The sounds, the music and the pictures were made for this kit.
- Mira's voice is computer speech: Kokoro-82M, voice "af_heart", Apache 2.0 licence. To use your own voice, put your recordings into the lines of **Settings/Story**.
- The letters are Rajdhani by Indian Type Foundry, SIL Open Font License. See `Fonts/OFL.txt`.
- The car model is yours. Check that you may use it before you publish the game.
