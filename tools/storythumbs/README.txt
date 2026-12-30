Pictures for Michael's, Franklin's and Trevor's clothes in the HUD's clothes store (GTA6Hud.DrawThumb drew a number).
Each piece on its own, no body, as Lucia's luth_ pictures: rendered in Blender from the game's own model and texture.
Needs Blender 5 with Sollumz 2.8, CodeWalker's cwtool.exe (~/.claude/codewalker-mcp) and the game's files.

1. jobs.py           wardrobe_story.txt -> jobs.txt (one line per picture: dict|texture|ped|slot|...)
2. extract from x64v.rpf (OpenIV, or vmod rpf_extract with the game's keys) into <assets>:
     models\cdimages\streamedpeds_players.rpf\player_{zero,one,two}\*.ydd and *_diff_*.ytd
     models\cdimages\streamedpedprops.rpf\player_{zero,one,two}_p\p_head_*, p_ears_* (.ydd and _diff_ .ytd)
3. render\ytd2png.py <assets> <tex>                      each diffuse texture as PNG
4. render\plan.py jobs.txt <assets> <tex> plan.json      model + texture (+ every colour of it) per picture
5. blender --background --python render\render_blender.py -- plan.json <renders>
     imports each model (bind pose), takes out the skin painted into the clothes' textures (the character's
     skin colour, the same in all of a piece's colours), renders it on its own, orthographic, lit as luth_
6. render\finish.py <renders> <thumbs> [--sheet sheet.png]   on luth_'s grey (90, 93, 99), 96 x 96
7. pack.py <thumbs> <txd>    vist_<m|f|t>_<slot>.ytd.xml + .dds (DXT1, 1 level) for CodeWalker's XML import;
     the .ytd files go into vihudfonts.rpf (Legacy as they are, Enhanced converted to gen9).
A piece with nothing to show (clean shave: a 4 x 4 stand-in texture) gets no picture and keeps its number.
8. addto.py <dlc.rpf> x64/models/cdimages/vihudfonts.rpf <out dlc.rpf> <folder of .ytd>   puts them in the pack
     (takes the inner archive out and back: cwtool's rpf_add through a nested path breaks the pack for GTA)
Jason (the kit's model, not ours): render\jason.py <folder with jdfinal.*> jasonA|jasonB <assets> <tex> jobs_jason.txt
splits his one .ydd into a file per drawable and lists his pieces; then steps 4-7 as above. His dictionaries,
vist_j<joaat of his drawable counts>, go with the Jason kit, not vihudfonts.
