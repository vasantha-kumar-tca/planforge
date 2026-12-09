using System.Reflection;
using System.Xml.Linq;

namespace ReqMapper.ArchitectureTests;

/// <summary>
/// Enforces the dependency direction described in docs/architecture.md.
/// Rules are allow-lists: an assembly may reference only the ReqMapper assemblies listed for it.
/// The compiler drops unused project references, so these rules check real usage.
/// </summary>
public sealed class DependencyRuleTests
{
    private const string ResultsNamespace = "ReqMapper.Domain.Results";
    private const string AgentFrameworkNamespace = "Microsoft.Agents.AI";
    private const string McpNamespace = "ModelContextProtocol";
    private const string OpenTelemetryNamespace = "OpenTelemetry";

    // The document packages and their namespaces: PdfPig in Infrastructure only (ADR 0011); DocumentFormat.OpenXml in
    // Infrastructure (text extraction) and Agents.Presentation (deck rendering, ADR 0051).
    private const string OpenXmlPackage = "DocumentFormat.OpenXml";
    private const string PresentationProject = "ReqMapper.Agents.Presentation";
    private const string InfrastructureProject = "ReqMapper.Infrastructure";
    private static readonly string[] _documentPackagePrefixes = ["PdfPig", "DocumentFormat.OpenXml"];
    private static readonly string[] _documentNamespaces = ["UglyToad.PdfPig", "DocumentFormat.OpenXml"];

    // The OpenAI SDK, its adapter to IChatClient and its HTTP core: ADR 0010 allows them in Infrastructure only.
    private static readonly string[] _openAiPackages = ["OpenAI", "Microsoft.Extensions.AI.OpenAI", "System.ClientModel"];

    public static TheoryData<string, string[]> AllowedReqMapperReferences => new()
    {
        { "ReqMapper.Agents.Abstractions", [] },
        { "ReqMapper.Agents", ["ReqMapper.Agents.Abstractions"] },
        { "ReqMapper.Agents.Presentation", ["ReqMapper.Agents.Abstractions"] },
        { "ReqMapper.Domain", [] },
        { "ReqMapper.Application.Contracts", ["ReqMapper.Domain", "ReqMapper.Agents.Abstractions"] },
        { "ReqMapper.Application", ["ReqMapper.Application.Contracts", "ReqMapper.Domain", "ReqMapper.Agents.Abstractions"] },
        {
            "ReqMapper.Infrastructure",
            ["ReqMapper.Domain", "ReqMapper.Application.Contracts", "ReqMapper.Agents", "ReqMapper.Agents.Abstractions", "ReqMapper.Agents.Presentation"]
        },
        { "ReqMapper.Api", ["ReqMapper.Application", "ReqMapper.Application.Contracts", "ReqMapper.Infrastructure", "ReqMapper.Domain"] },
    };

    [Theory]
    [MemberData(nameof(AllowedReqMapperReferences))]
    public void Assembly_references_only_the_ReqMapper_assemblies_it_is_allowed_to(string assemblyName, string[] allowed)
    {
        Assembly assembly = Layers.All.Single(a => a.GetName().Name == assemblyName);

        string[] actual = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .OfType<string>()
            .Where(name => name.StartsWith("ReqMapper.", StringComparison.Ordinal))
            .ToArray();

        actual.Except(allowed).ShouldBeEmpty($"{assemblyName} has a forbidden dependency.");
    }

    [Fact]
    public void Agents_library_does_not_depend_on_any_host_framework()
    {
        foreach (Assembly assembly in Layers.AgentsLibrary)
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny("Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite")
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void Domain_does_not_depend_on_any_framework()
    {
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Domain)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft", "System.Net.Http", "System.Data")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Domain, result));
    }

    [Fact]
    public void Api_uses_no_Entity_Framework_Core_type()
    {
        // The Api references Microsoft.EntityFrameworkCore.Design only so that `dotnet ef` can use it as
        // the startup project. Persistence belongs to Infrastructure.
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Api)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Api, result));
    }

    [Fact]
    public void Api_uses_only_the_Result_types_from_the_Domain()
    {
        // ADR 0021: the Api may use ReqMapper.Domain.Results and nothing else from the Domain.
        // The forbidden list comes from the Domain assembly, so a new Domain type is forbidden without
        // editing this test. Full type names are listed because the namespace "ReqMapper.Domain" would
        // prefix-match "ReqMapper.Domain.Results" too.
        string[] forbiddenDomainTypes = Layers.Domain.GetTypes()
            .Where(type => !type.IsNested && !IsInResultsNamespace(type))
            .Select(type => type.FullName)
            .OfType<string>()
            .ToArray();

        forbiddenDomainTypes.ShouldNotBeEmpty("The Domain assembly should have types outside Results.");

        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Api)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenDomainTypes)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Api, result));
    }

    [Fact]
    public void Application_uses_no_Entity_Framework_Core_type()
    {
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Application)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Application, result));
    }

    [Fact]
    public void OpenAI_packages_are_referenced_only_by_Infrastructure()
    {
        string sourceRoot = Path.Combine(RepositoryRoot(), "src");

        string[] offenders = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(project => Path.GetFileNameWithoutExtension(project) != "ReqMapper.Infrastructure")
            .Where(project => XDocument.Load(project).Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Any(package => package is not null && _openAiPackages.Contains(package)))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToArray();

        offenders.ShouldBeEmpty("Only ReqMapper.Infrastructure may reference the OpenAI SDK packages (ADR 0010).");
    }

    [Fact]
    public void No_assembly_but_Infrastructure_uses_an_OpenAI_type()
    {
        // Agents library, Domain, Application and Api reach a model only through IChatClient (ADR 0003, ADR 0010).
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Infrastructure))
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(_openAiPackages)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void No_assembly_references_the_OpenAI_assemblies_except_Infrastructure()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Infrastructure))
        {
            string[] openAiReferences = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .OfType<string>()
                .Where(name => _openAiPackages.Contains(name))
                .ToArray();

            openAiReferences.ShouldBeEmpty($"{assembly.GetName().Name} must not reference the OpenAI SDK.");
        }
    }

    [Fact]
    public void Agent_Framework_packages_are_referenced_only_by_the_agents_and_presentation_projects()
    {
        string sourceRoot = Path.Combine(RepositoryRoot(), "src");
        string[] allowedProjects = ["ReqMapper.Agents", "ReqMapper.Agents.Presentation"];

        string[] offenders = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(project => !allowedProjects.Contains(Path.GetFileNameWithoutExtension(project)))
            .Where(project => XDocument.Load(project).Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Any(package => package is not null && package.StartsWith(AgentFrameworkNamespace, StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToArray();

        offenders.ShouldBeEmpty("Only Agents and Agents.Presentation may reference Microsoft.Agents.AI* (the packed library carries it transitively).");
    }

    [Fact]
    public void Agent_Framework_workflows_package_is_referenced_by_Agents_and_by_no_contract_project()
    {
        const string WorkflowsPackage = "Microsoft.Agents.AI.Workflows";
        string sourceRoot = Path.Combine(RepositoryRoot(), "src");

        string[] referencing = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(project => XDocument.Load(project).Descendants("PackageReference")
                .Any(reference => (string?)reference.Attribute("Include") == WorkflowsPackage))
            .Select(project => Path.GetFileNameWithoutExtension(project))
            .ToArray();

        referencing.ShouldContain("ReqMapper.Agents");
        referencing.ShouldNotContain("ReqMapper.Agents.Abstractions");

        string[] abstractionsReferences = Layers.AgentsAbstractions.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .OfType<string>()
            .Where(name => name.StartsWith(AgentFrameworkNamespace, StringComparison.Ordinal))
            .ToArray();

        abstractionsReferences.ShouldBeEmpty("Abstractions must stay free of Microsoft Agent Framework, including the workflows package.");
    }

    [Fact]
    public void Agent_Framework_packages_are_never_marked_private_in_the_agents_library()
    {
        // No PrivateAssets: the packed library must carry Microsoft Agent Framework as a NuGet dependency.
        string sourceRoot = Path.Combine(RepositoryRoot(), "src", "Agents");

        string[] hidden = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .SelectMany(project => XDocument.Load(project).Descendants("PackageReference"))
            .Where(reference => ((string?)reference.Attribute("Include"))?.StartsWith(AgentFrameworkNamespace, StringComparison.Ordinal) == true)
            .Where(reference => reference.Attribute("PrivateAssets") is not null || reference.Element("PrivateAssets") is not null)
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .ToArray();

        hidden.ShouldBeEmpty();
    }

    [Fact]
    public void No_assembly_but_Agents_and_Presentation_uses_an_Agent_Framework_type()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Agents && assembly != Layers.AgentsPresentation))
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOn(AgentFrameworkNamespace)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void Document_packages_are_referenced_only_by_the_projects_that_may_use_them()
    {
        string sourceRoot = Path.Combine(RepositoryRoot(), "src");

        string[] offenders = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(project => XDocument.Load(project).Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Any(package => package is not null && !MayReference(Path.GetFileNameWithoutExtension(project), package) && IsDocumentPackage(package)))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToArray();

        offenders.ShouldBeEmpty("PdfPig: Infrastructure only (ADR 0011). DocumentFormat.OpenXml: Infrastructure and Agents.Presentation only (ADR 0051).");
    }

    [Fact]
    public void Agents_Presentation_references_OpenXml_and_not_PdfPig()
    {
        string project = Path.Combine(RepositoryRoot(), "src", "Agents", PresentationProject, PresentationProject + ".csproj");

        string[] packages = XDocument.Load(project).Descendants("PackageReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .ToArray();

        packages.ShouldContain(OpenXmlPackage);
        packages.ShouldNotContain("PdfPig");
    }

    [Fact]
    public void Agents_and_Abstractions_use_no_OpenXml_type()
    {
        foreach (Assembly assembly in new[] { Layers.Agents, Layers.AgentsAbstractions })
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOn(OpenXmlPackage)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void Infrastructure_references_both_document_extraction_packages()
    {
        string project = Path.Combine(RepositoryRoot(), "src", "App", "ReqMapper.Infrastructure", "ReqMapper.Infrastructure.csproj");

        string[] packages = XDocument.Load(project).Descendants("PackageReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .ToArray();

        packages.ShouldContain("PdfPig");
        packages.ShouldContain("DocumentFormat.OpenXml");
    }

    [Fact]
    public void No_assembly_but_Infrastructure_and_Presentation_uses_a_document_type()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Infrastructure))
        {
            string[] forbidden = assembly == Layers.AgentsPresentation ? ["UglyToad.PdfPig"] : _documentNamespaces;
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbidden)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void No_assembly_references_the_document_extraction_assemblies_except_Infrastructure()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Infrastructure))
        {
            string[] forbiddenPrefixes = assembly == Layers.AgentsPresentation ? ["UglyToad.PdfPig"] : _documentNamespaces;
            string[] references = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .OfType<string>()
                .Where(name => forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
                .ToArray();

            references.ShouldBeEmpty($"{assembly.GetName().Name} must not reference PdfPig or DocumentFormat.OpenXml.");
        }
    }

    [Fact]
    public void The_MCP_client_package_is_referenced_only_by_Infrastructure()
    {
        string sourceRoot = Path.Combine(RepositoryRoot(), "src");

        string[] offenders = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(project => Path.GetFileNameWithoutExtension(project) != "ReqMapper.Infrastructure")
            .Where(project => XDocument.Load(project).Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Any(package => package is not null && package.StartsWith(McpNamespace, StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToArray();

        offenders.ShouldBeEmpty("Only ReqMapper.Infrastructure may reference ModelContextProtocol* (ADR 0015).");
    }

    [Fact]
    public void Infrastructure_references_the_MCP_client_package()
    {
        string project = Path.Combine(RepositoryRoot(), "src", "App", "ReqMapper.Infrastructure", "ReqMapper.Infrastructure.csproj");

        XDocument.Load(project).Descendants("PackageReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .ShouldContain("ModelContextProtocol.Core");
    }

    [Fact]
    public void No_assembly_but_Infrastructure_uses_an_MCP_type()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Infrastructure))
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOn(McpNamespace)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void No_assembly_references_the_MCP_assemblies_except_Infrastructure()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Infrastructure))
        {
            string[] references = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .OfType<string>()
                .Where(name => name.StartsWith(McpNamespace, StringComparison.Ordinal))
                .ToArray();

            references.ShouldBeEmpty($"{assembly.GetName().Name} must not reference ModelContextProtocol.");
        }
    }

    [Fact]
    public void OpenTelemetry_packages_are_referenced_only_by_the_Api()
    {
        string[] offenders = Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(project => Path.GetFileNameWithoutExtension(project) != "ReqMapper.Api")
            .Where(project => XDocument.Load(project).Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Any(package => package is not null && package.StartsWith(OpenTelemetryNamespace, StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToArray();

        offenders.ShouldBeEmpty("Only ReqMapper.Api may reference OpenTelemetry* packages; libraries emit spans with System.Diagnostics.ActivitySource (ADR 0048).");
    }

    [Fact]
    public void The_Api_references_the_OpenTelemetry_exporter_and_hosting_packages()
    {
        string project = Path.Combine(RepositoryRoot(), "src", "App", "ReqMapper.Api", "ReqMapper.Api.csproj");

        string?[] packages = XDocument.Load(project).Descendants("PackageReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .ToArray();

        packages.ShouldContain("OpenTelemetry.Extensions.Hosting");
        packages.ShouldContain("OpenTelemetry.Exporter.OpenTelemetryProtocol");
    }

    [Fact]
    public void No_assembly_but_the_Api_uses_an_OpenTelemetry_type()
    {
        foreach (Assembly assembly in Layers.All.Where(assembly => assembly != Layers.Api))
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOn(OpenTelemetryNamespace)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    private static bool MayReference(string project, string package) =>
        project == InfrastructureProject || (project == PresentationProject && package.StartsWith(OpenXmlPackage, StringComparison.Ordinal));

    private static bool IsDocumentPackage(string package) =>
        _documentPackagePrefixes.Any(prefix => package.StartsWith(prefix, StringComparison.Ordinal));

    private static bool IsInResultsNamespace(Type type) =>
        type.Namespace is ResultsNamespace || type.Namespace?.StartsWith(ResultsNamespace + ".", StringComparison.Ordinal) == true;

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ReqMapper.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (ReqMapper.slnx) was not found above the test output.");
    }

    private static string Describe(Assembly assembly, NetArchTest.Rules.TestResult result) =>
        $"{assembly.GetName().Name} breaks the rule in: {string.Join(", ", result.FailingTypeNames ?? [])}";
}
