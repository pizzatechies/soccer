#!/bin/bash
# Builds the game rules four ways at once and runs every test in each. Fails if any of them fails.
#   release        the normal build
#   sanitize       catches bad memory use and undefined behaviour
#   clang-fma      another compiler, allowed to fuse multiply and add the way phone chips do
#   unity-macros   every file merged into one, with Unreal's macros defined
# Extra arguments go to the test runner, for example: tools/check.sh Golden
cd "$(dirname "$0")/.." || exit 1
out=.cmake-build
mkdir -p $out
args=("$@")

build() { # name, compiler, flags, extra cmake arguments
  local name=$1 cxx=$2 flags=$3; shift 3
  cmake -S . -B "$out/$name" -DCMAKE_CXX_COMPILER="$cxx" -DCMAKE_BUILD_TYPE=None -DCMAKE_CXX_FLAGS="$flags" "$@" \
    && cmake --build "$out/$name" -j "${JOBS:-2}" \
    && "$out/$name/run_tests" "${args[@]}"
}

names=(release sanitize clang-fma unity-macros)
pids=()
build release g++ "-O2" > $out/release.log 2>&1 & pids+=($!)
build sanitize g++ "-g -O1 -fsanitize=address,undefined -fno-sanitize-recover=all" > $out/sanitize.log 2>&1 & pids+=($!)
build clang-fma clang++ "-O2 -march=x86-64-v3 -ffp-contract=on" > $out/clang-fma.log 2>&1 & pids+=($!)
build unity-macros g++ "-O2 -include $PWD/tools/unreal_macros.h" -DCMAKE_UNITY_BUILD=ON > $out/unity-macros.log 2>&1 & pids+=($!)

failed=0
for i in "${!names[@]}"; do
  if wait "${pids[$i]}"; then
    echo "PASS ${names[$i]}: $(tail -1 "$out/${names[$i]}.log")"
  else
    failed=1
    echo "FAIL ${names[$i]} (unreal/$out/${names[$i]}.log):"
    grep -nE "error|FAIL|Error|runtime error|passed," "$out/${names[$i]}.log" | head -${LINES_SHOWN:-25}
  fi
done
exit $failed
