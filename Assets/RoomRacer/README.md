# Room Racer

Draw a race track over a real floor, boxes and ramps, and drive a toy car on it with a gamepad, a joystick or the Quest controllers. With a story in five chapters, free driving, races against up to three friends, music, sounds and effects. Works on Quest, or with mouse and keyboard in the Unity Editor.

Needs Unity 6 (6000.0 or newer) and URP. The Quest part also needs the Meta XR All-in-One SDK, version 210 or newer. Playing together needs the packages Netcode for GameObjects (2.7 or newer) and, for friends in other places, Multiplayer Services (2.0 or newer).

After you import a newer version of this kit, click **Room Racer > Bring Up To Date**.

## Try it without a headset

1. Click **Room Racer > Open Test Room**. The first time, this makes the settings, materials, prefabs and scene.
2. Press **Play**.
3. Click on the floor to add points, or press **L** for a finished track.

| Mouse and keyboard | Quest, right controller | What it does |
| --- | --- | --- |
| Left click | Trigger | Add a point |
| Click near the first ball | Trigger near the first ball | Close the loop |
| Hold the button and pull | Hold the trigger and pull | Pull the road along. Back at the first ball it closes by itself |
| Drag a ball | Hold the trigger on a ball | Move that point. Pulled far, the last ball of an open road makes more road |
| Z or Backspace | B | Undo |
| C | Hold B for 1 second | Clear everything |
| Right mouse + W A S D Q E | | Look and move |

Red road means a car can't drive there: too steep, too tight a bend, too low to pass under, or something is in the way. As soon as the loop is closed, the road mends itself: it moves a little to the side, just as far as the car needs. Where there is no way around, it stays red, and you can still drive on it.

Where the road meets another part of itself at the same height, the two merge into one joint. Point at the road, and the new point goes to the middle of it.

The road climbs over anything up to 20 cm high by itself. For something taller, put points on top of it or go around.

In the game you don't have to draw at all: **New road > Make one for me** looks for the free floor around you and lays a closed loop on it. **Another one** gives a different road, and **Change it myself** lets you move its balls. With a gamepad or a joystick in the hands, a push on the gas is enough to start on a finished road.

## The car

The kit brings its own car, BAWANDAR 01, 42 cm long. A new test room or Quest scene has it from the start. In a scene without a car, click **Room Racer > Add The Car**. It appears at the start line as soon as there is a track.

To drive another model:

1. Click the model in the Project window. Its wheels have to be separate parts, with "wheel" or "tire" in their names.
2. Open the test room or the Quest scene.
3. Click **Room Racer > Add Car From Selected Model**.

This makes a toy of 42 cm from the model, with new materials. The model file is not changed, and both scenes get the new car. These names do something: "brakelight" with a glowing material lights up when you brake, "turbine" spins, the parts "number_1" to "number_4" are the start numbers of the four players, and materials with "paint" in their name get the colour of the player.

| Xbox controller | Quest controllers | Keyboard, test room | What it does |
| --- | --- | --- | --- |
| Right trigger | Trigger | Up arrow | Go. Press halfway for half speed |
| Left trigger | Grip | Down arrow | Brake, then drive backwards |
| Left stick | Stick | Left and right arrows | Steer |
| A | A or Y | Space | Boost |
| B or RB | B | Right Shift | Handbrake |
| Y | X | R | Back on the track |

One Quest controller is enough, the left or the right one. With both, either hand drives, or both together. While you can still change the road, the right one draws, and only the left one drives. The left one draws too, while the right one is away. With the right one alone, the road in **Free drive** stays as it is, and pressing the stick puts the car back on the track.

In the test room, **F** makes the camera follow the car, and **T** lets the car drive itself.

## Add the game

1. Open the test room or the Quest scene.
2. Click **Room Racer > Add The Game**. Do the same in the other scene.
3. Press **Play**, or build it for your Quest.

A new Quest scene or test room gets the game by itself.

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

With the right Quest controller alone, hold B while the car stands still to pause. The left one alone chooses with X or the trigger, and goes back with Y.

The game also pauses by itself: while Meta's menu is open, while the headset is off the head, and when the gamepad goes away. Only a race with others goes on, and there your car rolls out.

Sparks and gates fill the boost. The bar above the car shows how much there is.

**Driving help** steers along a little and slows down for bends. Switch it off in the main menu or the pause menu. When the car leaves the road in a race, it goes back by itself after two seconds.

The game remembers your stars and best laps, and the road you drew in each scanned room.

## Controllers

The game finds out by itself what the player drives with: Xbox, PlayStation and Nintendo gamepads, any other gamepad, a joystick or a wheel that works as one, and the Quest controllers. A sign tells which one it found, and what its buttons do. All hints in the game use the names of those buttons.

Several can be switched on at the same time. To change to another one, the player just uses it, also in the middle of a race. A gamepad or a joystick that nobody knows gets a usual layout. When the one in use goes off during a race, the game waits, and goes on with that one or with any other.

**Settings > Controllers** in the game lists everything it found. **Try it out** shows every button and stick live. **Change the buttons** gives each job of a gamepad or a joystick another button: the headset remembers that for this kind.

In a room with friends, every player has a controller of their own kind, with their own buttons. The others only see what kind it is.

## Play together

Up to four people race at the same time, each on the road in their own room. Everybody sees the others' cars on their own road, and everybody drives the same number of metres.

1. Choose **Play together** in the main menu. The first time, the game says what it sends and asks whether that is fine.
2. **Quick race** goes into an open room, or opens one. **Make a room** lets you choose the distance, sparks, night and who can come. **Enter a code** takes you to a friend's room.
3. Choose **I'm ready**. When everybody is ready, the race starts.

The road gets wider when more cars come: 75 cm for two, 90 cm for three and 1.1 m for four, as far as there is room. The start line goes to a level, straight and wide part of it.

A room can live in four places. The first digit of its code says which one.

| Code | The server is | It needs |
| --- | --- | --- |
| 9 | One of the headsets, reached through Unity Relay | A project that is linked to Unity Cloud, in **Edit > Project Settings > Services** |
| 0 | One of the headsets, on the same Wi-Fi | Nothing |
| 0 | A computer on the same Wi-Fi | The program from **Room Racer > Server > Make For Windows, With A Window** |
| 1 to 8 | Your own servers on the internet | See below |

The server decides when a race starts, who got a spark first and who finished in which place. It also checks that no car is faster than it can be. When the server goes away, the players bring the room along, and the next one goes on with it. A player who loses the connection comes back into the same race within 90 seconds.

All headsets in a race need the same version of the game.

### Your own servers

1. In Unity Hub, add **Linux Dedicated Server Build Support** to your Unity version.
2. Click **Room Racer > Server > Make For Linux**, and copy the folder to each computer.
3. Open the UDP ports 7776 and 7777.
4. Start each one, with another digit from 1 to 8:

       RACER_SECRET=something-long ./RoomRacerServer -digit 1 -name Mumbai -next 2,3

5. Write them into **Settings/OnlineSettings > Servers**, one in a line:

       1 | Mumbai | in.example.com | 7777 | secure
       2 | Frankfurt | de.example.com | 7777 | secure

| Behind the program's name | What it does |
| --- | --- |
| -digit 1 | The codes of its rooms start with 1. Without a digit it is a server for the Wi-Fi at home |
| -name Mumbai | What the players see |
| -gameport 7777 | The game's port. The port before it answers questions |
| -rooms 50 | So many rooms at most |
| -next 2,3 | When it closes, its rooms move to these |
| -certificate cert.pem -key key.pem | Encrypts the connection. Then write **secure** behind the server in the list |
| -health file.txt | Writes this file every five seconds, so something else can see that it is alive |
| -robot | It is no server, but a player that drives by itself. For tests |

Every word can also be a variable of the computer, with RACER_ in front. Keep `RACER_SECRET` there, the same on all servers. With it they trust the rooms that come from each other. It is never in the game.

With **Newer Servers** in the same settings, the game reads a newer list from a web page. Then a new city needs no new version of the game.

## Before you publish it

- **Icon and logo.** They are in `Pictures`. **Bring Up To Date** puts them into a project that has none.
- **Your app's number.** Write it into **Meta > Platform > Edit Settings**. From then on the game asks the store at the start whether the player owns it. While you try things out, it only writes down the answer.
- **Make the file.** **Room Racer > Make The Store Version** first lists what is still missing, like your own signing key. Then it builds the file for the upload. This version turns away everybody who doesn't own the game, and has a new number each time. It asks the store to offer it to Quest 3 and 3S only.
- **Privacy.** **Settings > Privacy** in the game says what leaves the headset, and lets players delete their number on Unity's servers. The kit switches Unity's own reports off, so that this stays true. Meta also wants a web page with your privacy policy.
- **The car.** BAWANDAR 01 was drawn for this game, so it may go into the store. For any other model, check first that you may publish it.

## Put it on your Quest

1. Click **Room Racer > Open Quest Scene**. The first time, this makes a scene with Meta's camera rig, passthrough, your scanned room and the track builder. It also turns on passthrough and room data for the app.
2. Fix what **Window > Meta > Tools > Project Setup Tool** lists.
3. On the headset, scan the room with Space Setup, with your boxes and ramps already in place. You can skip this: see below.
4. Connect the headset with a USB cable and click **File > Build And Run**.
5. In the headset, allow the app to use your room data.
6. To drive with a gamepad, pair it in the headset: **Settings > Devices > Gamepad > Bluetooth settings**. In that same menu, keep **Use the gaze cursor** off. The Quest controllers work without that.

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
| Online | Playing together. Rules has no Unity in it, Net is the network, Relay is Unity's cloud, Game is what the player sees, Server is the program for a computer |
| Store | Asks Meta's store whether the player owns the game. Only compiled with Meta's platform SDK |
| Pictures | The icon, and the logo for the start |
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
    RoadMaker     lays a road by itself
    RoadMender    moves a drawn road past the things that are in its way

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
- **Settings/OnlineSettings**: your servers. The servers and the headsets take the speed of the cars from the car settings, so build both again after you change those.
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
- The car BAWANDAR 01 was drawn for this game. It copies no real car.
