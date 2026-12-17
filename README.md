# fort.desktop
fort.ind, but on windows! With all the features you want (and profiles!), made with winUI + C# ❤️ 

<img width="1311" height="826" alt="image" src="https://github.com/user-attachments/assets/c698b6b0-2d43-4ccc-a70f-96fbaa25c35e" />

# requirements
Must be at least on Windows 10 version 1803; the dependencies for the app are in the artifacts folder 
# installing
If you want a stable experience, get the latest [release](https://github.com/fort-ind/uwp/releases/latest), or if you like seeing what we are cooking and are okay with rough edges, go to the Actions tab and grab it from there (or use our [nightly.link](https://nightly.link/fort-ind/uwp/workflows/build-msix/master))
> [!IMPORTANT]
> the powershell script that automates the install for you will be removed in version 4.0 soon. This is to avoid AV vendors flagging fort.desktop as malware
### the included PS script (easiest :3)
Just run as admin, and you're good to go!
### installing using the appx and cer 
first install the .cer file to your local machine (otherwise it won't work 3:) click browse and select **trusted people**, NOT trusted root certificates authorities. Click next and Finish, and after that turn on developer mode in Windows. Then run the APPX file and click Install 
> [!TIP]
> If the script doesnt run (ps crashes right when you open it), right-click install.ps1 > properties > unblock file
### updating
fort.desktop can update itself :) when a new release is out you'll get a banner (or check in Settings > About), it downloads the update from GitHub and installs it when you restart the app. This only works if you installed a release or a build from the Actions tab
# buliding
its strongly recommended to build this app on windows 10 21H2, the easiest way is to open the .sln file in visual studio and click "build solution" or just click the green play button to actually see the app 
OR just run this :) doesn't make the actual app tho; just builds 
```bash
msbuild "Fort.ind UWP\Fort.ind UWP.csproj" /r /p:AppxPackageSigningEnabled=false /p:GenerateAppxPackageOnBuild=false
```
for some reason, those flags are needed otherwise, it explodes :( for more ways to actually build+develop the app [read the docs](https://docs.fort1nd.com/docs/fort.uwp%20docs+dev/building)
## ai disclousure
claude was used to help fix a icon bug a while ago. otherwise all code your seeing is fully human written and ai free. ai code review tools were not used, contrubuitons are welcome- but if your gonna use AI please disclose that :)
## Credits to the really cool dependencies we used
* [Windows Community Toolkit](https://github.com/CommunityToolkit/Windows) 
* [microsoft ui xaml](https://github.com/microsoft/microsoft-ui-XAML) 
* [Win2D](https://github.com/microsoft/win2d)
* [ImageSharp](https://github.com/SixLabors/ImageSharp) 