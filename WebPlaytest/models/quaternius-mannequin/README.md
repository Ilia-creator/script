# Mannequin (people)

The rigged, animated body used for every person in the web playtest.

- **Source:** Universal Animation Library (free/standard version) by Quaternius, https://quaternius.com
- **Licence:** CC0 1.0 (public domain); see `LICENSE.txt`. Credit is not required, but given here with thanks.
- **Changes:** trimmed to 9 animations (Idle, Idle_Talking, Walk, Walk_Formal, Jog, Sprint, Pistol_Idle, Pistol_Aim_Neutral, Death01). Only rotation tracks were kept (finger animation included), UVs were removed, and the skin weights were compressed.

Clothes, hair, faces and accessories are not part of this file. They are made in code inside `WebPlaytest/index.html`:
- clothes are painted on by body position;
- jackets, vests, shoes, boots, skirts and hair are skinned shells;
- glasses, caps, bags, backpacks, watches and the pistol are attached to bones.

When the page loads, the body is smoothed: the mannequin's separate parts are melted into one surface and the shading normals are softened. As a result, it reads as a person rather than a jointed doll.
The pistol, holster, draw (reach-and-grab with two-bone IK), recoil and muzzle flash are also made in code.
