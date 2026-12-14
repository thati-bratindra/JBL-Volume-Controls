#!/bin/bash
# Builds "build/JBL Volume Controls.app" (Apple silicon and Intel) and a zip of it, on a Mac with
# Xcode or the Command Line Tools installed (xcode-select --install). Needs macOS 14.2 or later to run.
set -euo pipefail
cd "$(dirname "$0")"

APP="build/JBL Volume Controls.app"
rm -rf build
mkdir -p "$APP/Contents/MacOS"

for arch in arm64 x86_64; do
    swiftc -O -swift-version 5 -parse-as-library -target "$arch-apple-macos14.2" \
        -o "build/JBLVolumeControls-$arch" Sources/*.swift
done
lipo -create -output "$APP/Contents/MacOS/JBLVolumeControls" build/JBLVolumeControls-arm64 build/JBLVolumeControls-x86_64
rm build/JBLVolumeControls-arm64 build/JBLVolumeControls-x86_64
cp Info.plist "$APP/Contents/Info.plist"

# Ad-hoc signature: enough to run on this Mac. Others will need to allow it once (see the README).
codesign --force --sign - "$APP"

ditto -c -k --keepParent "$APP" "build/JBLVolumeControls-mac.zip"
echo "Built $APP and build/JBLVolumeControls-mac.zip"
