using System.Runtime.CompilerServices;

// The runtime is part of the toolkit, not a feature: only it may use the host's loading machinery (ReloadController),
// which stays out of the compile surface third-party modules reference.
[assembly: InternalsVisibleTo("NivalisModdingToolkit.Runtime")]
