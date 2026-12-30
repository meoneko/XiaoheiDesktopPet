using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Validates Roslyn Code Mode scripts against local trust guardrails before execution,
/// blocking direct filesystem (<c>System.IO</c>), process-launching (<c>System.Diagnostics.Process</c>),
/// and host-termination APIs.
/// </summary>
public static class CodeModeGuardrailValidator
{
    public static IReadOnlyList<string> Validate(Compilation compilation)
    {
        ArgumentNullException.ThrowIfNull(compilation);

        var violations = new HashSet<string>(StringComparer.Ordinal);

        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            SyntaxNode root = tree.GetRoot();
            SemanticModel semanticModel = compilation.GetSemanticModel(tree);

            CheckLoadDirectives(root, violations);
            CheckUsingDirectives(root, violations);
            CheckReferencedSymbols(root, semanticModel, violations);
        }

        return violations.ToList();
    }

    private static void CheckLoadDirectives(SyntaxNode root, HashSet<string> violations)
    {
        foreach (SyntaxTrivia trivia in root.DescendantTrivia())
        {
            if (trivia.IsKind(SyntaxKind.ReferenceDirectiveTrivia) || trivia.IsKind(SyntaxKind.LoadDirectiveTrivia))
            {
                violations.Add($"Blocked directive '{trivia.ToString().Trim()}'. A script may only use the Studio Host APIs.");
            }
        }
    }

    private static void CheckUsingDirectives(SyntaxNode root, HashSet<string> violations)
    {
        foreach (UsingDirectiveSyntax usingDirective in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            string? name = usingDirective.Name?.ToString();
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (IsBlockedNamespace(name))
            {
                violations.Add(
                    $"Blocked namespace import 'using {name};'. "
                    + "Route all persistence and artifact output through Studio/Preview workspace APIs.");
            }
        }
    }

    private static void CheckReferencedSymbols(
        SyntaxNode root,
        SemanticModel semanticModel,
        HashSet<string> violations)
    {
        foreach (SyntaxNode node in root.DescendantNodes())
        {
            if (node is not (IdentifierNameSyntax or MemberAccessExpressionSyntax or ObjectCreationExpressionSyntax))
            {
                continue;
            }

            SymbolInfo symbolInfo = semanticModel.GetSymbolInfo(node);
            ISymbol? symbol = symbolInfo.Symbol ?? symbolInfo.CandidateSymbols.FirstOrDefault();
            if (symbol is null)
            {
                continue;
            }

            string? namespaceName = symbol.ContainingNamespace?.ToDisplayString();
            if (!string.IsNullOrEmpty(namespaceName) && IsBlockedNamespace(namespaceName))
            {
                string symbolDisplay = symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                violations.Add(
                    $"Blocked API '{symbolDisplay}' in namespace '{namespaceName}'. "
                    + "Route file and artifact operations through Studio/Preview workspace APIs.");
                continue;
            }

            string? typeName = symbol.ContainingType?.ToDisplayString() ?? (symbol as ITypeSymbol)?.ToDisplayString();
            if (!string.IsNullOrEmpty(typeName) && IsBlockedType(typeName, symbol.Name))
            {
                violations.Add(
                    $"Blocked API '{typeName}.{symbol.Name}' in Code Mode.");
            }
        }
    }

    private static bool IsBlockedNamespace(string namespaceName)
    {
        return string.Equals(namespaceName, "System.IO", StringComparison.Ordinal)
            || namespaceName.StartsWith("System.IO.", StringComparison.Ordinal)
            || string.Equals(namespaceName, "System.Diagnostics", StringComparison.Ordinal)
            || namespaceName.StartsWith("System.Diagnostics.", StringComparison.Ordinal)
            || string.Equals(namespaceName, "Microsoft.Win32", StringComparison.Ordinal)
            || namespaceName.StartsWith("Microsoft.Win32.", StringComparison.Ordinal);
    }

    private static bool IsBlockedType(string typeName, string memberName)
    {
        return string.Equals(typeName, "System.Environment", StringComparison.Ordinal)
            && (string.Equals(memberName, "Exit", StringComparison.Ordinal)
                || string.Equals(memberName, "FailFast", StringComparison.Ordinal));
    }
}
