using UnrealBuildTool;

public class PhoenixEditorTarget : TargetRules
{
    public PhoenixEditorTarget(TargetInfo target) : base(target)
    {
        Type = TargetType.Editor;
        DefaultBuildSettings = BuildSettingsVersion.Latest;
        IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
        ExtraModuleNames.Add("Phoenix");
    }
}
