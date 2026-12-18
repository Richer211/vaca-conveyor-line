# Conveyor Line

Place conveyor sections on a floor, snap them into one continuous line, and move cans and boxes along the belts.

## Open the project

1. Install Unity `6000.3.30f1`.
2. Open the `Project` folder (not the folder that contains this README).
3. Wait for the first import to finish. The three conveyor files are about 240 MB each, so this step is slow.
4. Open `Assets/Scenes/SampleScene.unity` and press Play.

## What you can do

- Choose Generic, Short, or Incline, then left-click the floor to place it.
- Move the ghost near the open end of an existing conveyor and it snaps into a continuous line. Hold Alt to place without snapping.
- Cans and boxes spawn at the start of a line, ride each belt, and transfer onto the next section. At the end of the line they leave after a short pause.
- An incline climbs, and a support post appears under a section that is no longer on the floor.
- Right-click removes a section. Z undoes the last placement. The demo button builds a short mixed line.
- Save and Load store the layout in `Project/Saves/layout.json` while running in the editor.

## Controls

| Input | Action |
| --- | --- |
| 1 / 2 / 3 | Generic, short, incline |
| Left click | Place |
| Right click | Remove the conveyor under the pointer |
| R | Rotate 90 degrees |
| Alt | Ignore snapping |
| Z | Undo |
| WASD | Pan |
| Right drag | Orbit |
| Scroll | Zoom |
| F | Frame the line |

## How it is put together

Each placed conveyor is a segment with an entrance socket and an exit socket. Snapping lines those sockets up, then links the segments. Product does not use physics. It travels from entrance to exit and is handed to the next segment. Socket positions come from the model bounds. An incline section rises from its entrance to its exit.

The conveyor and product models are the FBX files under `Project/Assets/Resources`.

## Tools

- Unity `6000.3.30f1`
- Universal Render Pipeline 17.3.0
- C#
- Git LFS, for the `.fbx` files

## Windows build and demo

Source: https://github.com/Richer211/vaca-conveyor-line

- `Deliverables/Zipped_Release/Conveyor_Line_Windows.zip` is a windowed 64-bit Windows player. Unzip it and run `Conveyor Line.exe`.
- `Deliverables/Video_Demo/Conveyor_Line.mp4` shows a section being placed, snapped onto the line, the incline climbing, and cans and boxes moving along the belts.
