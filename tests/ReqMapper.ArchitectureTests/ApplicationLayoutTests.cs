using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ReqMapper.ArchitectureTests;

/// <summary>
/// Enforces ADR 0038: the Application.Contracts boundary and the category-first folder layout of
/// ReqMapper.Application and ReqMapper.Application.Contracts.
/// </summary>
public sealed partial class ApplicationLayoutTests
{
    private const string ApplicationProject = "ReqMapper.Application";
    private const string ContractsProject = "ReqMapper.Application.Contracts";

    // The one list of feature folders. A new feature is added here deliberately, with its ADR or plan.
    private static readonly string[] _knownFeatures =
        ["BlueprintDiscussion", "Documents", "ExternalTools", "Integrations", "Ownership", "Planning", "Plans", "Progress", "Projects", "ResourcePool", "SkillAliases", "SwapSuggestions", "WhatIf"];

    private static readonly string[] _applicationRootFiles = ["AssemblyReference.cs", "DependencyInjection.cs"];
    private static readonly string[] _contractsRootFiles = ["AssemblyReference.cs"];

    // ADR 0038 "Enforcement": the contracts assembly stays free of persistence, web and AI-provider packages.
    // "Microsoft.Extensions.AI" and "OpenAI" also cover Microsoft.Extensions.AI.OpenAI.
    private static readonly string[] _forbiddenPrefixes =
        ["Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore", "Microsoft.Extensions.AI", "OpenAI"];

    [Fact]
    public void Infrastructure_project_does_not_reference_Application()
    {
        string project = Path.Combine(RepositoryRoot(), "src", "App", "ReqMapper.Infrastructure", "ReqMapper.Infrastructure.csproj");

        string[] referencedProjects = ProjectReferenceNames(project);

        referencedProjects.ShouldNotContain(ApplicationProject, "Infrastructure depends on ReqMapper.Application.Contracts, never on the use cases (ADR 0038).");
        referencedProjects.ShouldContain(ContractsProject);
    }

    [Fact]
    public void Infrastructure_assembly_does_not_reference_Application()
    {
        string[] references = Layers.Infrastructure.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .OfType<string>()
            .ToArray();

        references.ShouldNotContain(ApplicationProject);
    }

    [Fact]
    public void Application_contracts_reference_no_infrastructure_packages()
    {
        string project = Path.Combine(ProjectFolder(ContractsProject), ContractsProject + ".csproj");

        string[] packages = XDocument.Load(project).Descendants("PackageReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .Where(package => _forbiddenPrefixes.Any(prefix => package.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();

        packages.ShouldBeEmpty($"{ContractsProject} must stay free of persistence, web and AI-provider packages.");
    }

    [Fact]
    public void Application_contracts_use_no_types_from_infrastructure_packages()
    {
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.ApplicationContracts)
            .ShouldNot()
            .HaveDependencyOnAny(_forbiddenPrefixes)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue($"Offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Application_files_live_under_Services_Models_or_Helpers()
    {
        string[] offenders = SourceFiles(ApplicationProject)
            .Where(file => !IsAllowedApplicationPath(file))
            .ToArray();

        offenders.ShouldBeEmpty("Application files go in Services|Models/<Feature>/ or Helpers/<Feature>[/<Subfolder>]/ (ADR 0038).");
    }

    [Fact]
    public void Contracts_files_live_under_Repositories_Services_Handlers_or_Models()
    {
        string[] offenders = SourceFiles(ContractsProject)
            .Where(file => !IsAllowedContractsPath(file))
            .ToArray();

        offenders.ShouldBeEmpty("Contracts files go in Repositories|Services|Handlers|Models/<Feature>/ (ADR 0038).");
    }

    [Fact]
    public void Repositories_folder_holds_only_repository_ports()
    {
        Type[] contractTypes = Layers.ApplicationContracts.GetTypes();
        HashSet<Type> returned = contractTypes.Where(IsRepositoryPort).SelectMany(ReturnedTypes).ToHashSet();

        string[] offenders = contractTypes
            .Where(type => IsInNamespace(type, ContractsProject + ".Repositories"))
            .Where(type => !IsRepositoryPort(type) && !IsStore(type) && !returned.Contains(type))
            .Select(type => type.FullName ?? type.Name)
            .ToArray();

        offenders.ShouldBeEmpty("Types under Repositories are I*Repository, I*Store, or what an I*Repository method returns.");
    }

    [Fact]
    public void Handlers_folder_holds_only_one_method_handler_interfaces()
    {
        string[] offenders = Layers.ApplicationContracts.GetTypes()
            .Where(type => IsInNamespace(type, ContractsProject + ".Handlers"))
            .Where(type => !IsOneMethodHandlerPort(type))
            .Select(type => type.FullName ?? type.Name)
            .ToArray();

        offenders.ShouldBeEmpty("Types under Handlers are I*Handler interfaces declaring exactly one method (ADR 0038).");
    }

    private static bool IsOneMethodHandlerPort(Type type) =>
        type.IsInterface
        && type.Name.StartsWith('I')
        && type.Name.EndsWith("Handler", StringComparison.Ordinal)
        && type.GetMethods().Length == 1;

    [Theory]
    [InlineData(ApplicationProject)]
    [InlineData(ContractsProject)]
    public void Namespaces_follow_folders(string project)
    {
        string root = ProjectFolder(project);

        string[] offenders = SourceFiles(project)
            .Select(file => (File: file, Expected: ExpectedNamespace(project, file), Actual: DeclaredNamespace(Path.Combine(root, file))))
            .Where(entry => entry.Actual != entry.Expected)
            .Select(entry => $"{entry.File}: declares '{entry.Actual}', folder says '{entry.Expected}'")
            .ToArray();

        offenders.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Services/Documents/Handler.cs", true)]
    [InlineData("Models/Plans/Response.cs", true)]
    [InlineData("Helpers/Documents/Chunking/Chunker.cs", true)]
    [InlineData("Helpers/Planning/Presenter.cs", true)]
    [InlineData("DependencyInjection.cs", true)]
    [InlineData("Documents/Handler.cs", false)]
    [InlineData("Services/Documents/Sub/Handler.cs", false)]
    [InlineData("Models/Plans/Sub/Response.cs", false)]
    [InlineData("Helpers/Documents/Chunking/Deeper/Chunker.cs", false)]
    [InlineData("Services/Unknown/Handler.cs", false)]
    [InlineData("Services/Handler.cs", false)]
    [InlineData("Repositories/Plans/IPlanVersionRepository.cs", false)]
    [InlineData("Stray.cs", false)]
    public void Application_layout_rule_accepts_and_rejects_the_expected_paths(string path, bool allowed) =>
        IsAllowedApplicationPath(path).ShouldBe(allowed);

    [Theory]
    [InlineData("Repositories/Plans/IPlanVersionRepository.cs", true)]
    [InlineData("Services/Documents/IDocumentContentInspector.cs", true)]
    [InlineData("Handlers/Planning/IStartPlanningHandler.cs", true)]
    [InlineData("Models/Documents/LimitedReadStream.cs", true)]
    [InlineData("AssemblyReference.cs", true)]
    [InlineData("DependencyInjection.cs", false)]
    [InlineData("Helpers/Documents/Thing.cs", false)]
    [InlineData("Models/Documents/Sub/Thing.cs", false)]
    [InlineData("Repositories/Unknown/IThing.cs", false)]
    [InlineData("Repositories/IThing.cs", false)]
    public void Contracts_layout_rule_accepts_and_rejects_the_expected_paths(string path, bool allowed) =>
        IsAllowedContractsPath(path).ShouldBe(allowed);

    private static bool IsAllowedApplicationPath(string file)
    {
        string[] parts = file.Split('/');
        if (parts.Length == 1)
        {
            return _applicationRootFiles.Contains(parts[0]);
        }

        return parts[0] switch
        {
            "Services" or "Models" => parts.Length == 3 && _knownFeatures.Contains(parts[1]),
            "Helpers" => parts.Length is 3 or 4 && _knownFeatures.Contains(parts[1]),
            _ => false,
        };
    }

    private static bool IsAllowedContractsPath(string file)
    {
        string[] parts = file.Split('/');
        if (parts.Length == 1)
        {
            return _contractsRootFiles.Contains(parts[0]);
        }

        return parts.Length == 3
            && parts[0] is "Repositories" or "Services" or "Handlers" or "Models"
            && _knownFeatures.Contains(parts[1]);
    }

    private static bool IsRepositoryPort(Type type) =>
        type.IsInterface && type.Name.StartsWith('I') && type.Name.EndsWith("Repository", StringComparison.Ordinal);

    private static bool IsStore(Type type) =>
        type.IsInterface && type.Name.StartsWith('I') && type.Name.EndsWith("Store", StringComparison.Ordinal);

    private static bool IsInNamespace(Type type, string ns) =>
        type.Namespace == ns || type.Namespace?.StartsWith(ns + ".", StringComparison.Ordinal) == true;

    private static IEnumerable<Type> ReturnedTypes(Type repository) =>
        repository.GetMethods().SelectMany(method => Unwrap(method.ReturnType));

    // Task<IReadOnlyList<T>> admits T: the type itself plus every generic argument and array element.
    private static IEnumerable<Type> Unwrap(Type type)
    {
        yield return type;

        IEnumerable<Type> inner = type.IsGenericType ? type.GetGenericArguments() : [];
        if (type.IsArray && type.GetElementType() is Type element)
        {
            inner = [element];
        }

        foreach (Type nested in inner.SelectMany(Unwrap))
        {
            yield return nested;
        }
    }

    private static string[] SourceFiles(string project)
    {
        string root = ProjectFolder(project);
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(path => !path.StartsWith("obj/", StringComparison.Ordinal) && !path.StartsWith("bin/", StringComparison.Ordinal))
            .ToArray();
    }

    private static string ExpectedNamespace(string project, string file) =>
        string.Join('.', [project, .. file.Split('/')[..^1]]);

    private static string DeclaredNamespace(string path)
    {
        Match match = NamespaceDeclaration().Match(File.ReadAllText(path));
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    [GeneratedRegex(@"^\s*namespace\s+([\w.]+)\s*[;{]", RegexOptions.Multiline)]
    private static partial Regex NamespaceDeclaration();

    private static string[] ProjectReferenceNames(string project) =>
        XDocument.Load(project).Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')))
            .ToArray();

    private static string ProjectFolder(string project) => Path.Combine(RepositoryRoot(), "src", "App", project);

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ReqMapper.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (ReqMapper.slnx) was not found above the test output.");
    }
}
