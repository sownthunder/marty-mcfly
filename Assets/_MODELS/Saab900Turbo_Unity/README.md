# Saab 900 Turbo for Unity

A black classic Saab 900 Turbo three-door liftback modeled from the supplied reference photos. The cockpit, rear bench, luggage area, wheels, doors and rear hatch are modeled in 3D. Unseen areas and fine trim dimensions are interpreted from the references. The FBX uses separate named assemblies and a meter-scale vehicle. The full-detail mesh is intended for a close-up vehicle or showroom.

## Open in Unity Hub

1. Extract the ZIP. In Unity Hub select **Add → Add project from disk** and select the extracted **Saab900Turbo_Unity** folder, which contains `Assets`, `Packages` and `ProjectSettings`.
2. Open with **Unity 6.6 (6000.6.6f1)**. Let the import finish.
3. The project generates **Assets/Saab900Turbo/Saab900Turbo.prefab** and **Assets/Saab900Turbo/SaabShowroom.unity** on first import. If the showroom does not open automatically, use **Tools → Saab 900 Turbo → Build Prefab and Open Showroom**.
4. Press **Play**. Click a side door or the rear hatch to toggle it. The panel buttons also toggle each part individually. Right-drag to orbit, scroll to zoom, and choose **Cockpit** to inspect the instrument panel. You can also aim at a door with the center of the screen and press **E**.

## Bring the car into an existing project

Copy **Assets/Saab900Turbo** into the existing project's **Assets** folder at the same path. After import, use **Tools → Saab 900 Turbo → Build Prefab and Open Showroom**. Drag the generated **Saab900Turbo.prefab** into your game scene as a prop or add it as a visual child of your vehicle controller. Its root is ground-level with **+Z forward** and **+Y up**. The four wheels are separate assemblies centered on their axles. The included showroom uses the Built-in Render Pipeline.

Each interaction surface has a trigger collider that moves with its door. From your own interaction script, raycast with `QueryTriggerInteraction.Collide`, then call `hit.collider.GetComponentInParent<Saab900Turbo.SaabDoor>()?.Toggle()`. The component also provides `SetOpen(bool)` and `IsOpen`. Wheel physics, driving and player-seat logic can be supplied by your own vehicle controller.

## Source files

- **Assets/Saab900Turbo/Models/Saab900Turbo.fbx** contains the organized, material-batched mesh and the hinge and wheel pivots.
- **Assets/Saab900Turbo/Models/SaabMaterials.json** restores the paint, glazing and other material settings during prefab generation.
- **Saab900Turbo_Source.blend** contains the editable Blender assemblies, with individual parts and modifiers.
- **Previews** contains Blender renders of the delivered geometry.
