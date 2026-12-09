#!/bin/sh
set -eu
root="$1"
arch="$2"
case "$arch" in arm64|x64) ;; *) exit 1 ;; esac
signer=/tmp/quadrant-mac-tools/apple-codesign-0.29.0-x86_64-unknown-linux-musl/rcodesign
if [ ! -x "$signer" ]; then
  mkdir -p /tmp/quadrant-mac-tools
  tar -xf "$root/tools/rcodesign.tar.gz" -C /tmp/quadrant-mac-tools
fi
work=$(mktemp -d /tmp/quadrant-mac-package-XXXXXX)
unzip -q "$root/build/unsigned-$arch.zip" -d "$work"
app="$work/四象限便利贴.app"
"$signer" sign --timestamp-url none --code-signature-flags runtime --entitlements-xml-file "$root/build/entitlements.plist" --entitlements-xml-file "Contents/Frameworks/Electron Helper.app:$root/build/entitlements.plist" --entitlements-xml-file "Contents/Frameworks/Electron Helper (Renderer).app:$root/build/entitlements.plist" --entitlements-xml-file "Contents/Frameworks/Electron Helper (GPU).app:$root/build/entitlements.plist" --entitlements-xml-file "Contents/Frameworks/Electron Helper (Plugin).app:$root/build/entitlements.plist" "$app" > "$root/build/sign-$arch.log" 2>&1
# rcodesign verify currently rejects ad-hoc signatures for missing CMS.
# Keep diagnostics; verify-package.py independently checks the Mach-O page hashes.
"$signer" verify "$app/Contents/MacOS/Electron" > "$root/build/verify-$arch.log" 2>&1 || true
tar -cf "$root/build/signed-$arch.tar" -C "$work" '四象限便利贴.app'
printf '%s\n' "$work" > "$root/build/linux-work-$arch.txt"
printf 'Signed and exported %s\n' "$arch"
