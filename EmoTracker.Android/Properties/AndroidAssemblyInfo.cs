using System.Runtime.Versioning;

// GenerateAssemblyInfo is off (the shared Properties/AssemblyInfo.cs supplies
// the version attributes), which also stops the SDK emitting the platform
// attributes. Without them every Android API call raises CA1416.
// Keep in sync with TargetFramework / SupportedOSPlatformVersion in the csproj.
[assembly: TargetPlatform("android36.0")]
[assembly: SupportedOSPlatform("android24.0")]
