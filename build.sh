#!/bin/bash
set -eu
cd "$(dirname "$0")"
cargo test --locked --offline
cargo build --release --locked --offline
dotnet publish src/TufControl -p:DebugType=None -p:ContinuousIntegrationBuild=true -c Release --no-self-contained -o "$PWD/bin" "$@"
cp target/release/tuf-control-rs bin/
