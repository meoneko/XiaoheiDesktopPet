using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Makes every loop of a script look at <see cref="CodeModeDeadline"/>: .NET cannot end a thread from outside.
/// A single call that blocks for long is not covered.
/// </summary>
internal sealed class CodeModeLoopGuard : CSharpSyntaxRewriter
{
    private static readonly StatementSyntax Check = SyntaxFactory.ParseStatement(
        $"global::{typeof(CodeModeDeadline).FullName}.{nameof(CodeModeDeadline.ThrowIfPassed)}();");

    public static string Apply(SyntaxNode root) => new CodeModeLoopGuard().Visit(root).ToFullString();

    public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax node)
        => base.VisitWhileStatement(node.WithStatement(Guard(node.Statement)));

    public override SyntaxNode? VisitDoStatement(DoStatementSyntax node)
        => base.VisitDoStatement(node.WithStatement(Guard(node.Statement)));

    public override SyntaxNode? VisitForStatement(ForStatementSyntax node)
        => base.VisitForStatement(node.WithStatement(Guard(node.Statement)));

    public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node)
        => base.VisitForEachStatement(node.WithStatement(Guard(node.Statement)));

    public override SyntaxNode? VisitForEachVariableStatement(ForEachVariableStatementSyntax node)
        => base.VisitForEachVariableStatement(node.WithStatement(Guard(node.Statement)));

    public override SyntaxNode? VisitGotoStatement(GotoStatementSyntax node) => Guard(node);

    // Comments and directives keep their own lines: one that shares a line with the check would not compile.
    private static BlockSyntax Guard(StatementSyntax body)
    {
        if (body is BlockSyntax block)
        {
            StatementSyntax check = Check.WithTrailingTrivia(block.OpenBraceToken.TrailingTrivia);
            return block
                .WithOpenBraceToken(block.OpenBraceToken.WithTrailingTrivia())
                .WithStatements(block.Statements.Insert(0, check));
        }

        return SyntaxFactory.Block(Check, body.WithoutLeadingTrivia()).WithLeadingTrivia(body.GetLeadingTrivia());
    }
}
