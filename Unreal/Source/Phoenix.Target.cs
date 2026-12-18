using UnrealBuildTool;

public class PhoenixTarget : TargetRules
{
    public PhoenixTarget(TargetInfo target) : base(target)
    {
        Type = TargetType.Game;
        DefaultBuildSettings = BuildSettingsVersion.Latest;
        IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
        ExtraModuleNames.Add("Phoenix");
    }
}
