using System;
using System.Collections.Generic;
using System.Globalization;

namespace TextEditor
{
    public sealed class SemanticAnalyzer
    {
        private const string DeclaredTypeName = "double";

        private List<LexemeEntry> _lexemes;
        private int _position;
        private SymbolTable _symbolTable;
        private ProgramNode _programNode;
        private List<SemanticError> _errors;

        public sealed class SemanticAnalysisResult
        {
            public SemanticAnalysisResult()
            {
                Errors = new List<SemanticError>();
            }

            public ProgramNode AstRoot { get; set; }
            public List<SemanticError> Errors { get; set; }
            public bool IsSuccess
            {
                get { return Errors != null && Errors.Count == 0; }
            }
        }

        public SemanticAnalysisResult Analyze(LexicalAnalysisResult lexicalResult)
        {
            var result = new SemanticAnalysisResult();
            _lexemes = new List<LexemeEntry>();
            _position = 0;
            _symbolTable = new SymbolTable();
            _programNode = new ProgramNode(1, 1);
            _errors = new List<SemanticError>();

            if (lexicalResult != null && lexicalResult.Entries != null)
            {
                foreach (var lexeme in lexicalResult.Entries)
                {
                    if (lexeme.Kind != LexemeKind.Whitespace)
                    {
                        _lexemes.Add(lexeme);
                    }
                }
            }

            ParseProgram();

            result.AstRoot = _programNode;
            result.Errors = _errors;
            return result;
        }

        private void ParseProgram()
        {
            while (_position < _lexemes.Count)
            {
                ParseStatement();
            }
        }

        private void ParseStatement()
        {
            if (_position >= _lexemes.Count)
            {
                return;
            }

            int statementStartLine = CurrentLine();
            var statementTokens = new List<LexemeEntry>();

            while (_position < _lexemes.Count)
            {
                var current = CurrentLexeme();
                if (current == null)
                {
                    break;
                }

                if (current.Line > statementStartLine && statementTokens.Count > 0)
                {
                    break;
                }

                statementTokens.Add(current);
                _position++;

                if (current.Kind == LexemeKind.Semicolon)
                {
                    break;
                }
            }

            if (statementTokens.Count == 0)
            {
                return;
            }

            ProcessConstDeclaration(statementTokens);
        }

        private void ProcessConstDeclaration(IReadOnlyList<LexemeEntry> tokens)
        {
            if (tokens == null || tokens.Count < 6)
            {
                return;
            }

            if (tokens[0].Kind != LexemeKind.ConstKeyword ||
                tokens[1].Kind != LexemeKind.DoubleKeyword ||
                tokens[2].Kind != LexemeKind.Identifier ||
                tokens[3].Kind != LexemeKind.AssignmentOperator)
            {
                return;
            }

            int semicolonIndex = FindFirst(tokens, LexemeKind.Semicolon, 4);
            if (semicolonIndex < 0)
            {
                return;
            }

            LexemeEntry nameToken = tokens[2];
            var statementErrors = new List<SemanticError>();

            SymbolInfo alreadyDeclared = _symbolTable.Lookup(nameToken.Value);
            if (alreadyDeclared != null)
            {
                statementErrors.Add(new SemanticError(
                    nameToken.Value,
                    nameToken.Line,
                    nameToken.StartColumn,
                    string.Format(
                        "Ошибка: идентификатор \"{0}\" уже объявлен ранее (строка {1})",
                        nameToken.Value,
                        alreadyDeclared.DeclarationLine)));
                _errors.AddRange(statementErrors);
                return;
            }

            int expressionStart = 4;
            if (expressionStart >= semicolonIndex)
            {
                statementErrors.Add(new SemanticError(
                    nameToken.Value,
                    nameToken.Line,
                    nameToken.StartColumn,
                    "Ошибка: отсутствует выражение справа от '='"));
                _errors.AddRange(statementErrors);
                return;
            }

            int expressionIndex = expressionStart;
            ExpressionNode valueNode = ParseExpression(tokens, ref expressionIndex, semicolonIndex, statementErrors);
            if (valueNode != null && expressionIndex < semicolonIndex)
            {
                LexemeEntry unexpected = tokens[expressionIndex];
                statementErrors.Add(new SemanticError(
                    unexpected.Value,
                    unexpected.Line,
                    unexpected.StartColumn,
                    "Ошибка: некорректный фрагмент выражения"));
            }

            if (valueNode != null)
            {
                LexemeEntry expressionToken = tokens[expressionStart];
                ValidateTypeCompatibility(DeclaredTypeName, valueNode, expressionToken, statementErrors);
                ValidateNumericRange(valueNode, expressionToken, statementErrors);
            }

            if (statementErrors.Count > 0)
            {
                _errors.AddRange(statementErrors);
                return;
            }

            var typeNode = new TypeNode(DeclaredTypeName, tokens[1].Line, tokens[1].StartColumn);
            var constNode = new ConstDeclNode(
                nameToken.Value,
                new[] { "const" },
                typeNode,
                valueNode,
                nameToken.Line,
                nameToken.StartColumn);

            _programNode.AddDeclaration(constNode);
            _symbolTable.TryDeclare(new SymbolInfo(
                nameToken.Value,
                DeclaredTypeName,
                ResolveNumericValue(valueNode),
                nameToken.Line,
                nameToken.StartColumn));
        }

        private ExpressionNode ParseExpression(
            IReadOnlyList<LexemeEntry> tokens,
            ref int index,
            int endExclusive,
            List<SemanticError> statementErrors)
        {
            ExpressionNode left = ParseTerm(tokens, ref index, endExclusive, statementErrors);
            while (index < endExclusive &&
                   (tokens[index].Kind == LexemeKind.PlusOperator ||
                    tokens[index].Kind == LexemeKind.MinusOperator))
            {
                LexemeEntry opToken = tokens[index];
                index++;
                ExpressionNode right = ParseTerm(tokens, ref index, endExclusive, statementErrors);
                if (left == null || right == null)
                {
                    return null;
                }

                left = new BinaryExpressionNode(
                    opToken.Kind == LexemeKind.PlusOperator ? BinaryOperatorKind.Add : BinaryOperatorKind.Subtract,
                    left,
                    right,
                    opToken.Line,
                    opToken.StartColumn,
                    ResolveBinaryType(left, right));
            }

            return left;
        }

        private ExpressionNode ParseTerm(
            IReadOnlyList<LexemeEntry> tokens,
            ref int index,
            int endExclusive,
            List<SemanticError> statementErrors)
        {
            ExpressionNode left = ParseFactor(tokens, ref index, endExclusive, statementErrors);
            while (index < endExclusive &&
                   (tokens[index].Kind == LexemeKind.MultiplyOperator ||
                    tokens[index].Kind == LexemeKind.DivideOperator))
            {
                LexemeEntry opToken = tokens[index];
                index++;
                ExpressionNode right = ParseFactor(tokens, ref index, endExclusive, statementErrors);
                if (left == null || right == null)
                {
                    return null;
                }

                left = new BinaryExpressionNode(
                    opToken.Kind == LexemeKind.MultiplyOperator ? BinaryOperatorKind.Multiply : BinaryOperatorKind.Divide,
                    left,
                    right,
                    opToken.Line,
                    opToken.StartColumn,
                    ResolveBinaryType(left, right));
            }

            return left;
        }

        private ExpressionNode ParseFactor(
            IReadOnlyList<LexemeEntry> tokens,
            ref int index,
            int endExclusive,
            List<SemanticError> statementErrors)
        {
            if (index >= endExclusive)
            {
                return null;
            }

            LexemeEntry token = tokens[index];

            if (token.Kind == LexemeKind.PlusOperator)
            {
                index++;
                return ParseFactor(tokens, ref index, endExclusive, statementErrors);
            }

            if (token.Kind == LexemeKind.MinusOperator)
            {
                index++;
                ExpressionNode operand = ParseFactor(tokens, ref index, endExclusive, statementErrors);
                if (operand == null)
                {
                    return null;
                }

                double? numericOperand = ResolveNumericValue(operand);
                if (numericOperand.HasValue)
                {
                    string text = (-numericOperand.Value).ToString("G17", CultureInfo.InvariantCulture);
                    return new DoubleLiteralNode(text, -numericOperand.Value, token.Line, token.StartColumn);
                }

                return new BinaryExpressionNode(
                    BinaryOperatorKind.Subtract,
                    new DoubleLiteralNode("0", 0, token.Line, token.StartColumn),
                    operand,
                    token.Line,
                    token.StartColumn,
                    ResolveBinaryType(new DoubleLiteralNode("0", 0, token.Line, token.StartColumn), operand));
            }

            if (token.Kind == LexemeKind.LeftParenthesis)
            {
                index++;
                ExpressionNode inner = ParseExpression(tokens, ref index, endExclusive, statementErrors);
                if (index >= endExclusive || tokens[index].Kind != LexemeKind.RightParenthesis)
                {
                    statementErrors.Add(new SemanticError(
                        token.Value,
                        token.Line,
                        token.StartColumn,
                        "Ошибка: отсутствует закрывающая скобка ')'"));
                    return null;
                }

                index++;
                return inner;
            }

            if (token.Kind == LexemeKind.FloatingPointNumber || token.Kind == LexemeKind.IntegerNumber)
            {
                index++;
                if (!TryParseNumericLiteral(token.Value, out double value))
                {
                    statementErrors.Add(new SemanticError(
                        token.Value,
                        token.Line,
                        token.StartColumn,
                        string.Format("Ошибка: значение \"{0}\" выходит за допустимые пределы типа {1}", token.Value, DeclaredTypeName)));
                    return null;
                }

                return new DoubleLiteralNode(token.Value, value, token.Line, token.StartColumn);
            }

            if (token.Kind == LexemeKind.StringLiteral)
            {
                index++;
                return new StringLiteralNode(token.Value, token.Line, token.StartColumn);
            }

            if (token.Kind == LexemeKind.Identifier)
            {
                index++;
                SymbolInfo symbol = _symbolTable.Lookup(token.Value);
                if (symbol == null)
                {
                    // Для локальных оптимизационных примеров разрешаем символические
                    // идентификаторы (например, x + 0), даже если они не объявлены ранее.
                    return new IdentifierNode(token.Value, DeclaredTypeName, token.Line, token.StartColumn);
                }

                return new IdentifierNode(token.Value, symbol.TypeName, token.Line, token.StartColumn);
            }

            if (token.Kind == LexemeKind.Error)
            {
                index++;
                statementErrors.Add(new SemanticError(
                    token.Value,
                    token.Line,
                    token.StartColumn,
                    "Ошибка: недопустимый символ в выражении"));
                return null;
            }

            index++;
            statementErrors.Add(new SemanticError(
                token.Value,
                token.Line,
                token.StartColumn,
                "Ошибка: ожидался операнд"));
            return null;
        }

        private static string ResolveBinaryType(ExpressionNode left, ExpressionNode right)
        {
            if (left == null || right == null)
            {
                return "unknown";
            }

            return string.Equals(left.TypeName, DeclaredTypeName, StringComparison.Ordinal) &&
                   string.Equals(right.TypeName, DeclaredTypeName, StringComparison.Ordinal)
                ? DeclaredTypeName
                : "unknown";
        }

        private static void ValidateTypeCompatibility(
            string declaredTypeName,
            ExpressionNode valueNode,
            LexemeEntry valueToken,
            List<SemanticError> statementErrors)
        {
            if (valueNode == null)
            {
                return;
            }

            if (!string.Equals(valueNode.TypeName, declaredTypeName, StringComparison.Ordinal))
            {
                string actualType = string.IsNullOrWhiteSpace(valueNode.TypeName) ? "unknown" : valueNode.TypeName;
                statementErrors.Add(new SemanticError(
                    valueToken.Value,
                    valueToken.Line,
                    valueToken.StartColumn,
                    string.Format(
                        "Ошибка: значение типа \"{0}\" не совместимо с объявленным типом \"{1}\"",
                        actualType,
                        declaredTypeName)));
            }
        }

        private void ValidateNumericRange(
            ExpressionNode valueNode,
            LexemeEntry valueToken,
            List<SemanticError> statementErrors)
        {
            double? value = ResolveNumericValue(valueNode);
            if (!value.HasValue)
            {
                return;
            }

            if (double.IsNaN(value.Value) || double.IsInfinity(value.Value))
            {
                statementErrors.Add(new SemanticError(
                    valueToken.Value,
                    valueToken.Line,
                    valueToken.StartColumn,
                    string.Format("Ошибка: значение \"{0}\" выходит за допустимые пределы типа {1}", valueToken.Value, DeclaredTypeName)));
            }
        }

        private double? ResolveNumericValue(ExpressionNode valueNode)
        {
            if (valueNode == null)
            {
                return null;
            }

            var literalNode = valueNode as DoubleLiteralNode;
            if (literalNode != null)
            {
                return literalNode.Value;
            }

            var identifierNode = valueNode as IdentifierNode;
            if (identifierNode != null)
            {
                SymbolInfo symbol = _symbolTable.Lookup(identifierNode.Name);
                if (symbol != null)
                {
                    return symbol.NumericValue;
                }
            }

            var binaryNode = valueNode as BinaryExpressionNode;
            if (binaryNode != null)
            {
                double? left = ResolveNumericValue(binaryNode.Left);
                double? right = ResolveNumericValue(binaryNode.Right);
                if (!left.HasValue || !right.HasValue)
                {
                    return null;
                }

                switch (binaryNode.OperatorKind)
                {
                    case BinaryOperatorKind.Add:
                        return left.Value + right.Value;
                    case BinaryOperatorKind.Subtract:
                        return left.Value - right.Value;
                    case BinaryOperatorKind.Multiply:
                        return left.Value * right.Value;
                    case BinaryOperatorKind.Divide:
                        return Math.Abs(right.Value) < 1e-15 ? (double?)null : left.Value / right.Value;
                }
            }

            return null;
        }

        private static int FindFirst(IReadOnlyList<LexemeEntry> tokens, LexemeKind kind, int start)
        {
            if (tokens == null)
            {
                return -1;
            }

            for (int i = Math.Max(0, start); i < tokens.Count; i++)
            {
                if (tokens[i].Kind == kind)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool TryParseNumericLiteral(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            if (!double.TryParse(
                text,
                NumberStyles.Float | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out value))
            {
                return false;
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            int significantDigits = CountSignificantDigits(text);
            return significantDigits <= 15;
        }

        private static int CountSignificantDigits(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return 0;
            }

            string cleaned = text.Trim();
            if (cleaned.StartsWith("+", StringComparison.Ordinal) || cleaned.StartsWith("-", StringComparison.Ordinal))
            {
                cleaned = cleaned.Substring(1);
            }

            int digits = 0;
            foreach (char ch in cleaned)
            {
                if (ch >= '0' && ch <= '9')
                {
                    digits++;
                }
            }

            return digits;
        }

        private LexemeEntry CurrentLexeme()
        {
            if (_position >= 0 && _position < _lexemes.Count)
            {
                return _lexemes[_position];
            }

            return null;
        }

        private int CurrentLine()
        {
            LexemeEntry lexeme = CurrentLexeme();
            return lexeme != null ? lexeme.Line : 1;
        }
    }
}
