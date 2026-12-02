#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
usage() { cat <<'HELP'
Usage: Tools/store-build.sh android|ios --version X.Y.Z --build-number N [--build-only|--xcode-only]
Uploads to internal testing by default. --build-only builds without upload; --xcode-only exports the iOS Xcode project.
Required: installed Unity editor matching ProjectSettings/ProjectVersion.txt, fastlane for upload.
Android upload: RL_PLAY_JSON (service-account JSON path), RL_ANDROID_PACKAGE (Play app id).
iOS export: RL_APPLE_TEAM_ID; RL_EXPORT_OPTIONS is optional (automatic signing by default).
iOS upload: RL_ASC_KEY_JSON (fastlane App Store Connect API key JSON path).
Optional: RL_UNITY (editor binary), RL_OUTPUT_DIR. The user must choose unused build numbers.
HELP
}
[[ $# -gt 0 ]] || { usage; exit 2; }
platform=$1; shift
config=${RL_CONFIG:-"$HOME/.config/running-late/store.env"}
if [[ -f $config ]]; then set -a; source "$config"; set +a; fi
version=''; number=''; upload=1; xcode_only=0
while [[ $# -gt 0 ]]; do
 case "$1" in
 --version) [[ $# -ge 2 ]] || exit 2; version=$2; shift 2;;
 --build-number) [[ $# -ge 2 ]] || exit 2; number=$2; shift 2;;
 --upload) upload=1; shift;;
 --build-only) upload=0; shift;;
 --xcode-only) upload=0; xcode_only=1; shift;;
 --help|-h) usage; exit 0;;
 *) echo "Unknown option: $1" >&2; usage; exit 2;;
 esac
done
[[ "$platform" == android || "$platform" == ios ]] || { usage; exit 2; }
if (( xcode_only )) && [[ $platform != ios ]]; then echo "--xcode-only is only for iOS." >&2; exit 2; fi
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo 'Provide --version X.Y.Z' >&2; exit 2; }
[[ "$number" =~ ^[1-9][0-9]*$ ]] || { echo 'Provide a positive --build-number' >&2; exit 2; }
editor_version=$(awk '/m_EditorVersion:/ {print $2; exit}' "$ROOT/ProjectSettings/ProjectVersion.txt")
unity_bin=${RL_UNITY:-/Applications/Unity/Hub/Editor/$editor_version/Unity.app/Contents/MacOS/Unity}
[[ -x "$unity_bin" ]] || { echo "Missing Unity $editor_version: $unity_bin" >&2; exit 1; }
if [[ "$platform" == ios ]]; then
 command -v xcodebuild >/dev/null || { echo 'Xcode is required.' >&2; exit 1; }
 if (( ! xcode_only )); then
  [[ -n ${RL_APPLE_TEAM_ID:-} ]] || { echo "Set RL_APPLE_TEAM_ID in $config or your environment; for an unsigned Xcode project use --xcode-only." >&2; exit 1; }
  if [[ -n ${RL_EXPORT_OPTIONS:-} && ! -f $RL_EXPORT_OPTIONS ]]; then echo "RL_EXPORT_OPTIONS file not found." >&2; exit 1; fi
 fi
fi
if (( upload )); then
 command -v fastlane >/dev/null || { echo 'fastlane is required for upload.' >&2; exit 1; }
 if [[ $platform == android ]]; then
  [[ -f ${RL_PLAY_JSON:-} && -n ${RL_ANDROID_PACKAGE:-} ]] || { echo 'Set RL_PLAY_JSON and RL_ANDROID_PACKAGE.' >&2; exit 1; }
 else
  [[ -f ${RL_ASC_KEY_JSON:-} ]] || { echo 'Set RL_ASC_KEY_JSON to an existing fastlane API key JSON.' >&2; exit 1; }
 fi
fi
out=${RL_OUTPUT_DIR:-"$ROOT/Builds/store-test/$platform/$version-$number"}
if [[ -e "$out" ]]; then
  base="$out"; attempt=2
  while [[ -e "$base-attempt-$attempt" ]]; do attempt=$((attempt + 1)); done
  out="$base-attempt-$attempt"
  echo "Previous output preserved; using $out"
fi
mkdir -p "$out"
export RL_PLATFORM=$platform RL_VERSION=$version RL_BUILD_NUMBER=$number
if [[ $platform == android ]]; then RL_OUTPUT="$out/RunningLate.aab"; else RL_OUTPUT="$out/xcode"; fi
export RL_OUTPUT
printf 'Building %s version %s (%s). Confirm build number is unused in the store.\n' "$platform" "$version" "$number"
"$unity_bin" -batchmode -quit -nographics -projectPath "$ROOT" -buildTarget "$([[ $platform == android ]] && echo Android || echo iOS)" -executeMethod QuickStoreBuild.Build -logFile "$out/unity.log" || { echo "Unity failed; see $out/unity.log" >&2; exit 1; }
if [[ $platform == android ]]; then
 [[ -f $RL_OUTPUT ]] || { echo 'AAB missing after build.' >&2; exit 1; }
 echo "BUILD SUCCEEDED: $RL_OUTPUT"
 if (( upload )); then
  fastlane supply --aab "$RL_OUTPUT" --package_name "$RL_ANDROID_PACKAGE" --json_key "$RL_PLAY_JSON" --track internal --skip_upload_metadata true --skip_upload_images true --skip_upload_screenshots true
  echo 'UPLOAD COMPLETED. Google Play processing and tester availability are not verified.'
 fi
else
 if (( xcode_only )); then echo "XCODE PROJECT EXPORTED: $RL_OUTPUT (not archived, signed, or uploaded)"; exit 0; fi
 if [[ -z ${RL_EXPORT_OPTIONS:-} ]]; then
  RL_EXPORT_OPTIONS="$out/exportOptions.plist"
  /usr/bin/plutil -create xml1 "$RL_EXPORT_OPTIONS"
  /usr/bin/plutil -insert method -string app-store-connect "$RL_EXPORT_OPTIONS"
  /usr/bin/plutil -insert signingStyle -string automatic "$RL_EXPORT_OPTIONS"
  /usr/bin/plutil -insert teamID -string "$RL_APPLE_TEAM_ID" "$RL_EXPORT_OPTIONS"
 fi
 if [[ -f "$RL_OUTPUT/Podfile" ]]; then
  command -v pod >/dev/null || { echo 'CocoaPods is required: install it and rerun the build. Unity created a Podfile.' >&2; exit 1; }
  echo 'Installing CocoaPods dependencies...'
  (cd "$RL_OUTPUT" && pod install) > "$out/cocoapods.log" 2>&1 || { echo "CocoaPods failed; see $out/cocoapods.log" >&2; exit 1; }
  [[ -d "$RL_OUTPUT/Unity-iPhone.xcworkspace" ]] || { echo "CocoaPods did not create Unity-iPhone.xcworkspace; see $out/cocoapods.log" >&2; exit 1; }
  xcode_input=(-workspace "$RL_OUTPUT/Unity-iPhone.xcworkspace")
 elif [[ -d "$RL_OUTPUT/Unity-iPhone.xcworkspace" ]]; then
  xcode_input=(-workspace "$RL_OUTPUT/Unity-iPhone.xcworkspace")
 else
  xcode_input=(-project "$RL_OUTPUT/Unity-iPhone.xcodeproj")
 fi
 xcodebuild "${xcode_input[@]}" -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' -archivePath "$out/RunningLate.xcarchive" DEVELOPMENT_TEAM="$RL_APPLE_TEAM_ID" CODE_SIGN_STYLE=Automatic -allowProvisioningUpdates archive > "$out/xcode-archive.log" 2>&1 || { echo "Archive failed; see $out/xcode-archive.log" >&2; exit 1; }
 xcodebuild -exportArchive -archivePath "$out/RunningLate.xcarchive" -exportPath "$out/ipa" -exportOptionsPlist "$RL_EXPORT_OPTIONS" -allowProvisioningUpdates >"$out/xcode-export.log" 2>&1 || { echo "Export failed; see $out/xcode-export.log" >&2; exit 1; }
 shopt -s nullglob; ipas=("$out"/ipa/*.ipa); [[ ${#ipas[@]} == 1 ]] || { echo 'Expected exactly one IPA.' >&2; exit 1; }
 echo "BUILD SUCCEEDED: ${ipas[0]}"
 if (( upload )); then
  fastlane pilot upload --ipa "${ipas[0]}" --api_key_path "$RL_ASC_KEY_JSON" --skip_waiting_for_build_processing true
  echo 'UPLOAD COMPLETED. Apple processing and tester availability are not verified.'
 fi
fi
