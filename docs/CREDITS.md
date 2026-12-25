# Third-party assets added in the rewrite

| File | Source | Licence |
|---|---|---|
| `Assets/Game/Art/Textures/Rock_*.jpg` | [ambientCG Rock035](https://ambientcg.com/view?id=Rock035) | CC0 |
| `Assets/Game/Art/Textures/Planet_Jupiter.jpg` | [NASA/JPL/Space Science Institute, Cassini's Best Maps of Jupiter, PIA07782](https://science.nasa.gov/photojournal/cassinis-best-maps-of-jupiter-cylindrical-map/) | Free to use, credit requested |
| `Assets/Game/Art/Textures/Planet_Mars.jpg` | [USGS Astrogeology, Mars Viking Global Color Mosaic 925m](https://astrogeology.usgs.gov/search/map/mars_viking_global_color_mosaic_925m) | Public domain |
| `Assets/Game/Art/Textures/Planet_Moon*.jpg` | [NASA/Goddard Space Flight Center Scientific Visualization Studio, CGI Moon Kit](https://svs.gsfc.nasa.gov/4720) | Free to use, credit requested |
| `Assets/Game/Art/Textures/StarMap.exr` | [NASA/Goddard Space Flight Center Scientific Visualization Studio, Deep Star Maps 2020](https://svs.gsfc.nasa.gov/4851) | Public domain, credit requested |

The planet textures are made from these maps by `Tools/Art/planets.py`.

`Rock_Mask.jpg`: green = occlusion, blue and red = roughness (packed from the same set).

# Chat of the computer players

Not part of the repository: `Tools/ChatLab/get-model.sh` downloads both into `Models/`, and the Windows build copies them beside the game.

| File | Source | Licence |
|---|---|---|
| `Models/MiniCPM5-2B-Q4_K_M.gguf` | [OpenBMB, MiniCPM5-2B](https://huggingface.co/openbmb/MiniCPM5-2B-GGUF) | Apache 2.0 |
| `Models/llama-*/` | [llama.cpp b13368](https://github.com/ggml-org/llama.cpp), with the LLVM OpenMP library | MIT; Apache 2.0 with LLVM exceptions |
