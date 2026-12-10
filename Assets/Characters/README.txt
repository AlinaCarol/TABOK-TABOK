DROP YOUR 3D CHARACTERS HERE
============================

Put these files in this folder (res://Assets/Characters/):

    boy.glb      the boy student
    girl.glb     the girl student
    chicken.glb  the chicken

.gltf, .fbx and .obj also work (same base names). Meshy exports .glb, which is the easiest.

What the game does with them automatically:
  - scales the model to a player-sized height (AssetHeight in Scripts/Player.cs)
  - stands it on the ground and centers it
  - turns it to face the hop direction

If the model walks backwards, change AssetYawOffsetDegrees in Scripts/Player.cs
(180 by default, since glTF/Meshy models face +Z and this game faces -Z).

If a file is missing, the built-in voxel student (boy and girl match the drafts in Assets/Drafts/) is used instead,
so you can add boy.glb, girl.glb and chicken.glb one at a time.
Look for "[Player] using 3D asset ..." in Godot's Output panel to confirm a file was picked up.
