#!/usr/bin/env bash
set -euo pipefail

source_dir=/workspace/e2e-sample
build_dir="$(mktemp -d "${TMPDIR:-/tmp}/teamcity-e2e.XXXXXX")"
trap 'rm -rf "$build_dir"' EXIT

cp -R "$source_dir/." "$build_dir/"
find "$build_dir" -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +

dotnet test "$build_dir/E2ESample.sln" \
  --logger 'logger://teamcity' \
  --logger 'console;verbosity=normal'
