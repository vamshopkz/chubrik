#!/bin/zsh
# Waits for the Unity license to be refreshed (Unity Hub sign-in), then builds the Mac version and runs the podhat/heart test.
L=~/Library/Unity/licenses/UnityEntitlementLicense.xml
old=$(grep -oE '<UpdateDate>[^<]*' $L | head -1)
for i in $(seq 1 2400); do
  now=$(grep -oE '<UpdateDate>[^<]*' $L | head -1)
  [ "$now" != "$old" ] && break
  sleep 3
done
[ "$now" = "$old" ] && { echo "LICENSE NOT UPDATED"; exit 1; }
echo "license updated: $now"
cd ~/CODE/chubrik/UnityProject
nice -n 15 /Applications/Unity/Hub/Editor/6000.3.21f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath "$PWD" -executeMethod BuildScript.BuildMac -job-worker-count 3 -quit -logFile "$HOME/CODE/chubrik/buildmac.log"
echo "build exit $?"
grep -E "error CS|No valid" ~/CODE/chubrik/buildmac.log | head
rm -rf ~/CODE/chubrik/podhatshots; mkdir -p ~/CODE/chubrik/podhatshots
cd ~/CODE/chubrik
Bin=$(ls UnityProject/Builds/Mac/Chubrik.app/Contents/MacOS/* | head -1)
"$Bin" -autotest -podhat -admincode "$(cat keys/admin_code.txt)" -shots ~/CODE/chubrik/podhatshots -screen-width 1600 -screen-height 900 -logFile ~/CODE/chubrik/podhattest.log
echo "test done"
cat ~/CODE/chubrik/podhatshots/autotest.txt 2>/dev/null | head -40
