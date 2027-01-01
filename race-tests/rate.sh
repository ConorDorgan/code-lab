#!/bin/sh
# How hard each course is, for the hidden RATING in tools/maps.py: falls in one go at it by a decent runner with no upgrades.
# It's measured for Decent and for Good (practised) runners, and maps.py says how the two make a RATING.
# rate.sh [runs each] [skill: Decent, Good or Perfect] [course ids] [seconds at most each]
# PATIENCE is how long it may take from one checkpoint to the next, and JOBS how many run at once.
cd "$(dirname "$0")/.." && dotnet build race-tests -c Release -v q --nologo 2>&1 | grep " error " | sort -u
OUT="${TMPDIR:-${TEMP:-/tmp}}/rates-$$.txt"
RATE="$OUT" RUNS=$1 SKILL=$2 ONLY=$3 LIMIT=$4 dotnet test race-tests -c Release --no-build --nologo --filter "FullyQualifiedName~RateTests" > /dev/null
cat "$OUT"
