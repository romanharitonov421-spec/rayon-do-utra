using UnrealBuildTool;

public class Phoenix : ModuleRules
{
    public Phoenix(ReadOnlyTargetRules target) : base(target)
    {
        bUseUnity = false;
        PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
        PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "InputCore", "Json" });
        PrivateDependencyModuleNames.AddRange(new[] {
            "Projects", "PhysicsCore", "Sockets", "Networking", "Slate", "SlateCore", "glTFRuntime"
        });
    }
}
