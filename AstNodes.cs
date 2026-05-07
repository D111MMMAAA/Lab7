using System;
using System.Collections.Generic;
using System.Linq;

namespace TextEditor
{
    public abstract class AstNode
    {
        protected AstNode(int line, int column)
        {
            Line = line;
            Column = column;
        }

        public int Line { get; private set; }
        public int Column { get; private set; }
        public abstract string NodeType { get; }
        public virtual IReadOnlyList<AstNode> Children
        {
            get { return Array.Empty<AstNode>(); }
        }

        public abstract string GetDisplayText();
    }

    public sealed class ProgramNode : AstNode
    {
        private readonly List<ConstDeclNode> _declarations = new List<ConstDeclNode>();

        public ProgramNode(int line, int column)
            : base(line, column)
        {
        }

        public override string NodeType
        {
            get { return "ProgramNode"; }
        }

        public IReadOnlyList<ConstDeclNode> Declarations
        {
            get { return _declarations; }
        }

        public override IReadOnlyList<AstNode> Children
        {
            get { return _declarations.Cast<AstNode>().ToList(); }
        }

        public void AddDeclaration(ConstDeclNode node)
        {
            if (node != null)
            {
                _declarations.Add(node);
            }
        }

        public override string GetDisplayText()
        {
            return "ProgramNode";
        }
    }

    public sealed class ConstDeclNode : AstNode
    {
        private readonly List<string> _modifiers;
        private readonly List<AstNode> _children = new List<AstNode>();

        public ConstDeclNode(
            string name,
            IReadOnlyList<string> modifiers,
            TypeNode declaredType,
            ExpressionNode value,
            int line,
            int column)
            : base(line, column)
        {
            Name = name ?? string.Empty;
            _modifiers = modifiers != null ? new List<string>(modifiers) : new List<string>();
            DeclaredType = declaredType;
            Value = value;

            if (DeclaredType != null)
            {
                _children.Add(DeclaredType);
            }

            if (Value != null)
            {
                _children.Add(Value);
            }
        }

        public override string NodeType
        {
            get { return "ConstDeclNode"; }
        }

        public string Name { get; private set; }
        public IReadOnlyList<string> Modifiers
        {
            get { return _modifiers; }
        }

        public TypeNode DeclaredType { get; private set; }
        public ExpressionNode Value { get; private set; }

        public override IReadOnlyList<AstNode> Children
        {
            get { return _children; }
        }

        public override string GetDisplayText()
        {
            string modifiers = _modifiers.Count == 0 ? "[]" : "[" + string.Join(", ", _modifiers) + "]";
            return string.Format("ConstDeclNode (name: \"{0}\", modifiers: {1})", Name, modifiers);
        }
    }

    public sealed class TypeNode : AstNode
    {
        public TypeNode(string name, int line, int column)
            : base(line, column)
        {
            Name = name ?? string.Empty;
        }

        public override string NodeType
        {
            get { return "TypeNode"; }
        }

        public string Name { get; private set; }

        public override string GetDisplayText()
        {
            return string.Format("TypeNode (name: \"{0}\")", Name);
        }
    }

    public abstract class ExpressionNode : AstNode
    {
        protected ExpressionNode(string typeName, int line, int column)
            : base(line, column)
        {
            TypeName = typeName ?? string.Empty;
        }

        public string TypeName { get; private set; }
    }

    public enum BinaryOperatorKind
    {
        Add,
        Subtract,
        Multiply,
        Divide
    }

    public sealed class BinaryExpressionNode : ExpressionNode
    {
        private readonly List<AstNode> _children = new List<AstNode>();

        public BinaryExpressionNode(
            BinaryOperatorKind operatorKind,
            ExpressionNode left,
            ExpressionNode right,
            int line,
            int column,
            string typeName = "double")
            : base(typeName, line, column)
        {
            OperatorKind = operatorKind;
            Left = left;
            Right = right;

            if (Left != null)
            {
                _children.Add(Left);
            }

            if (Right != null)
            {
                _children.Add(Right);
            }
        }

        public override string NodeType
        {
            get { return "BinaryExpressionNode"; }
        }

        public BinaryOperatorKind OperatorKind { get; private set; }
        public ExpressionNode Left { get; private set; }
        public ExpressionNode Right { get; private set; }

        public override IReadOnlyList<AstNode> Children
        {
            get { return _children; }
        }

        public override string GetDisplayText()
        {
            return string.Format("BinaryExpressionNode ({0})", GetOperatorDisplayName(OperatorKind));
        }

        private static string GetOperatorDisplayName(BinaryOperatorKind kind)
        {
            switch (kind)
            {
                case BinaryOperatorKind.Add:
                    return "+";
                case BinaryOperatorKind.Subtract:
                    return "-";
                case BinaryOperatorKind.Multiply:
                    return "*";
                case BinaryOperatorKind.Divide:
                    return "/";
                default:
                    return "?";
            }
        }
    }

    public sealed class DoubleLiteralNode : ExpressionNode
    {
        public DoubleLiteralNode(string sourceText, double value, int line, int column)
            : base("double", line, column)
        {
            SourceText = sourceText ?? string.Empty;
            Value = value;
        }

        public override string NodeType
        {
            get { return "DoubleLiteralNode"; }
        }

        public string SourceText { get; private set; }
        public double Value { get; private set; }

        public override string GetDisplayText()
        {
            return string.Format("DoubleLiteralNode (value: {0})", SourceText);
        }
    }

    public sealed class IntegerLiteralNode : ExpressionNode
    {
        public IntegerLiteralNode(string sourceText, int line, int column)
            : base("int", line, column)
        {
            SourceText = sourceText ?? string.Empty;
        }

        public override string NodeType
        {
            get { return "IntegerLiteralNode"; }
        }

        public string SourceText { get; private set; }

        public override string GetDisplayText()
        {
            return string.Format("IntegerLiteralNode (value: {0})", SourceText);
        }
    }

    public sealed class StringLiteralNode : ExpressionNode
    {
        public StringLiteralNode(string sourceText, int line, int column)
            : base("string", line, column)
        {
            SourceText = sourceText ?? string.Empty;
        }

        public override string NodeType
        {
            get { return "StringLiteralNode"; }
        }

        public string SourceText { get; private set; }

        public override string GetDisplayText()
        {
            return string.Format("StringLiteralNode (value: {0})", SourceText);
        }
    }

    public sealed class IdentifierNode : ExpressionNode
    {
        public IdentifierNode(string name, string resolvedTypeName, int line, int column)
            : base(resolvedTypeName, line, column)
        {
            Name = name ?? string.Empty;
            ResolvedTypeName = resolvedTypeName ?? string.Empty;
        }

        public override string NodeType
        {
            get { return "IdentifierNode"; }
        }

        public string Name { get; private set; }
        public string ResolvedTypeName { get; private set; }

        public override string GetDisplayText()
        {
            return string.Format("IdentifierNode (name: \"{0}\")", Name);
        }
    }
}
