#!/bin/bash
# The art pack: tools/art.sh check          runs its tests (needs Python with numpy, opencv and Pillow)
#               tools/art.sh build [parts]  makes everything again: textures, pitch, goal, stadium, crowd, people, manifest
#               tools/art.sh preview <shot> <picture.png> [width height samples]   (also needs OpenEXR and pyoidn)
#               tools/art.sh icon           renders the app's icon again and puts it in the Android, iPhone, web and store files (also needs OpenEXR and pyoidn)
# Needs Blender 4.0 as "blender" (or BLENDER=path). Building the people fetches MakeHuman's CC0 pack (281 MB) once.
# If PYTHON is set, it is used in place of python3.
cd "$(dirname "$0")/../Art/Source" || exit 1
py=${PYTHON:-python3}; blender=${BLENDER:-blender}
log=../../.cmake-build/art; mkdir -p "$log"; log=$(cd "$log" && pwd)

model() { # script, arguments for it
  local s=$1; shift
  "$blender" -b --factory-startup --python-exit-code 1 --python "$s" -- "$@"
}
step() { # name, command...: runs it, keeps its output, says how it went
  local name=$1 start=$SECONDS; shift
  if "$@" > "$log/$name.log" 2>&1; then echo "done   $name ($((SECONDS - start)) s)"; else echo "FAILED $name: $log/$name.log"; grep -E "Error|error:" "$log/$name.log" | tail -3; return 1; fi
}
all() { local failed=0 p; for p in "$@"; do wait "$p" || failed=1; done; return $failed; } # waits for these jobs

pitch()   { step tex_pitch "$py" tex_pitch.py & a=$!; step pitch model pitch.py & all $a $!; }
goal()    { step tex_goal_ball "$py" tex_goal_ball.py & a=$!; step goal_ball model goal_ball.py & all $a $!; }
stadium() { step tex_stadium "$py" tex_stadium.py & a=$!; step stadium model stadium.py & all $a $!; }
crowd()   { step crowd model crowd.py && step crowd_people model crowd_people.py "$log/crowd" && step tex_crowd "$py" tex_crowd.py "$log/crowd"; }
people()  {
  # The pack comes first, then the cloth, which the kit's folds are drawn from.
  step pack "$py" -c 'import mh_assets; mh_assets.pack()' && step bodies model player.py player keeper || return 1
  step heads_a model player.py 01 02 03 04 & a=$!; step heads_b model player.py 05 06 07 08 & b=$!
  step tex_kit "$py" tex_kit.py & c=$!; { step tex_hair "$py" tex_hair.py && step tex_head "$py" tex_head.py; } & all $a $b $c $!
}

case ${1:-check} in
  check) cd ../tests && exec "$py" -m unittest ;;
  build) shift; for part in "${@:-pitch goal stadium crowd people}"; do for p in $part; do $p || exit 1; done; done; step manifest "$py" manifest.py ;;
  preview)
    shot=$2 out=$(realpath -m "$OLDPWD/$3"); script=preview.py; grep -q "^def shot_$shot()" preview_player.py && script=preview_player.py
    model $script "$shot" "$log/$shot.exr" "${4:-1280}" "${5:-720}" "${6:-24}" > "$log/preview.log" 2>&1 && "$py" preview_post.py "$log/$shot.exr" "$out" 1.0 0.4 && echo "$3" ;;
  icon) step icon model icon.py icon "$log/icon.exr" 2304 2304 44 && "$py" icon_post.py "$log/icon.exr" "$log/icon.png" && "$py" icon_post.py "$log/icon.png" --install ;;
  *) sed -n 2,7p "../../tools/art.sh"; exit 2 ;;
esac
