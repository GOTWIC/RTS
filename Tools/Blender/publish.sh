# Copies a finished asset from the staging folder RTS_ART_OUT to the game; the mask goes last because Unity takes it as "finished".
# sh publish.sh Ship_X
d="$(dirname "$0")/../../Assets/Game/Art/Models"
for s in .fbx _BaseColor.png _Normal.png _Emission.png _Mask.png; do [ -f "$RTS_ART_OUT/$1$s" ] || { echo "missing $1$s"; exit 1; }; done
for s in .fbx _BaseColor.png _Normal.png _Emission.png _Mask.png; do cp "$RTS_ART_OUT/$1$s" "$d/" || exit 1; done
echo "published $1"
