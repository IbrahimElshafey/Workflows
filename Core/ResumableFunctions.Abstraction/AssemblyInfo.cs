using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// In SDK-style projects such as this one, several assembly attributes that were historically
// defined in this file are now automatically added during build and populated with
// values defined in project properties. For details of which attributes are included
// and how to customise this process see: https://aka.ms/assembly-info-properties


// Setting ComVisible to false makes the types in this assembly not visible to COM
// components.  If you need to access a type in this assembly from COM, set the ComVisible
// attribute to true on that type.

[assembly: ComVisible(false)]

// The following GUID is for the ID of the typelib if this project is exposed to COM.

[assembly: Guid("6c1ef3e5-25cf-467d-93cc-eef24f7820ce")]
[assembly: InternalsVisibleTo("ResumableFunctions.Definition")]
[assembly: InternalsVisibleTo("ResumableFunctions.Runner")]
[assembly: InternalsVisibleTo("ResumableFunctions.Hosting.InProcess")]
[assembly: InternalsVisibleTo("ResumableFunctions.Storage.Tests")]
[assembly: InternalsVisibleTo("ResumableFunctions.Runner.Tests")]
[assembly: InternalsVisibleTo("ResumableFunctions.Orchestrator")]
[assembly: InternalsVisibleTo("ResumableFunctions.Orchestrator.Data.EF")]
[assembly: InternalsVisibleTo("ResumableFunctions.Storage.EntityFrameworkCore")]
[assembly: InternalsVisibleTo("ResumableFunctions.TestShell")]
[assembly: InternalsVisibleTo("ResumableFunctions.OutOfProcess.Tests")]

[assembly: InternalsVisibleTo("ResumableFunctions.Authoring")]
[assembly: InternalsVisibleTo("ResumableFunctions.Serialization")]
