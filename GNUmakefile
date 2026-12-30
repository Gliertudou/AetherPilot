release : AetherPilot/bin/ReleaseMin/net8.0-windows/win-x64/publish/AetherPilot.exe

UnlockerStub/UnlockerStub.dll :
	make -C $(@D)

AetherPilot/Resources/%.dll : UnlockerStub/%.dll
	cp $^ $@

AetherPilot/bin/%/net8.0-windows/win-x64/publish/AetherPilot.exe : AetherPilot/AetherPilot.csproj AetherPilot/Resources/UnlockerStub.dll
	dotnet publish $< -c $* -r win-x64 -f net8.0-windows --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=false

clean :
	rm -rf UnlockerStub/UnlockerStub.dll AetherPilot/Resources/UnlockerStub.dll.dll AetherPilot/bin
