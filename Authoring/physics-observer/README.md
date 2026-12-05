# Observer physics regression

Build this BepInEx test plugin against a disposable R.E.P.O. installation.

    dotnet build ObserverProbe.csproj -c Release -p:GameRoot=/path/to/isolated/REPO

Copy the test DLL and the version of StarlightCabaret being tested to the copy’s BepInEx plugins directory. Launch it offline with its game directory as the working directory and with `-batchmode -nographics`. Run this plugin separately from other test plugins that automatically exit the game. It writes `Observer2214.txt` and exits when finished.

The test activates a real stock grab component. It feeds a box, a sphere and a cylinder a delayed stop at 6 m/s. It also checks a regular 40 ms sample interval and a stop received between render frames. The same script has expectations for the 2.21.3 baseline and for the fixed client.
