using System;
using System.Collections.Generic;

namespace TextEditor
{
    public sealed class SyntaxAnalyzer
    {
        private List<LexemeEntry> _lexemes;
        private int _position;
        private List<SyntaxError> _errors;

        public sealed class SyntaxAnalysisResult
        {
            public bool IsSuccess { get; set; }
            public List<SyntaxError> Errors { get; set; }

            public SyntaxAnalysisResult()
            {
                Errors = new List<SyntaxError>();
                IsSuccess = true;
            }
        }

        public SyntaxAnalysisResult Analyze(LexicalAnalysisResult lexicalResult)
        {
            var result = new SyntaxAnalysisResult();

            if (lexicalResult == null || lexicalResult.Entries == null || lexicalResult.Entries.Count == 0)
            {
                result.Errors.Add(new SyntaxError("", 1, 1, "Пустой входной поток"));
                result.IsSuccess = false;
                return result;
            }

            _lexemes = new List<LexemeEntry>();
            _position = 0;
            _errors = new List<SyntaxError>();

            foreach (var lexeme in lexicalResult.Entries)
            {
                if (lexeme.Kind != LexemeKind.Whitespace)
                {
                    _lexemes.Add(lexeme);
                }
            }

            if (_lexemes.Count == 0)
            {
                result.Errors.Add(new SyntaxError("", 1, 1, "Пустой входной поток (только пробелы)"));
                result.IsSuccess = false;
                return result;
            }

            ParseProgram();

            result.Errors = _errors;
            result.IsSuccess = _errors.Count == 0;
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

            if (statementTokens.Count > 0)
            {
                ValidateStatement(statementTokens);
            }
        }

        private void ValidateStatement(IReadOnlyList<LexemeEntry> tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return;
            }

            foreach (var token in tokens)
            {
                if (token.Kind == LexemeKind.Error)
                {
                    _errors.Add(new SyntaxError(
                        token.Value,
                        token.Line,
                        token.StartColumn,
                        ConvertLexerErrorToMessage(token.ErrorMessage)));
                }
            }

            int index = 0;
            bool prefixOk = true;
            prefixOk &= Expect(tokens, ref index, LexemeKind.ConstKeyword, "'const'");
            prefixOk &= Expect(tokens, ref index, LexemeKind.DoubleKeyword, "'double'");
            prefixOk &= Expect(tokens, ref index, LexemeKind.Identifier, "идентификатор");
            prefixOk &= Expect(tokens, ref index, LexemeKind.AssignmentOperator, "'='");

            if (!prefixOk)
            {
                return;
            }

            if (index >= tokens.Count || tokens[index].Kind == LexemeKind.Semicolon)
            {
                AddMissing(tokens, index, "выражение");
                Expect(tokens, ref index, LexemeKind.Semicolon, "';'");
                return;
            }

            ParseExpression(tokens, ref index);
            Expect(tokens, ref index, LexemeKind.Semicolon, "';'");

            while (index < tokens.Count)
            {
                AddUnexpected(tokens[index], "';'");
                index++;
            }
        }

        private void ParseExpression(IReadOnlyList<LexemeEntry> tokens, ref int index)
        {
            ParseTerm(tokens, ref index);

            while (index < tokens.Count &&
                   (tokens[index].Kind == LexemeKind.PlusOperator ||
                    tokens[index].Kind == LexemeKind.MinusOperator))
            {
                index++;
                ParseTerm(tokens, ref index);
            }
        }

        private void ParseTerm(IReadOnlyList<LexemeEntry> tokens, ref int index)
        {
            ParseFactor(tokens, ref index);

            while (index < tokens.Count &&
                   (tokens[index].Kind == LexemeKind.MultiplyOperator ||
                    tokens[index].Kind == LexemeKind.DivideOperator))
            {
                index++;
                ParseFactor(tokens, ref index);
            }
        }

        private void ParseFactor(IReadOnlyList<LexemeEntry> tokens, ref int index)
        {
            if (index >= tokens.Count || tokens[index].Kind == LexemeKind.Semicolon)
            {
                AddMissing(tokens, index, "операнд");
                return;
            }

            LexemeEntry token = tokens[index];

            if (token.Kind == LexemeKind.PlusOperator || token.Kind == LexemeKind.MinusOperator)
            {
                index++;
                ParseFactor(tokens, ref index);
                return;
            }

            if (token.Kind == LexemeKind.LeftParenthesis)
            {
                index++;
                ParseExpression(tokens, ref index);
                Expect(tokens, ref index, LexemeKind.RightParenthesis, "')'");
                return;
            }

            if (IsPrimaryOperand(token.Kind))
            {
                index++;
                return;
            }

            if (token.Kind == LexemeKind.RightParenthesis)
            {
                AddUnexpected(token, "операнд");
                return;
            }

            AddUnexpected(token, "операнд");
            index++;
        }

        private static bool IsPrimaryOperand(LexemeKind kind)
        {
            return kind == LexemeKind.Identifier ||
                   kind == LexemeKind.FloatingPointNumber ||
                   kind == LexemeKind.IntegerNumber ||
                   kind == LexemeKind.StringLiteral;
        }

        private bool Expect(IReadOnlyList<LexemeEntry> tokens, ref int index, LexemeKind expectedKind, string expectedText)
        {
            if (index >= tokens.Count)
            {
                AddMissing(tokens, index, expectedText);
                return false;
            }

            LexemeEntry token = tokens[index];
            if (token.Kind == expectedKind)
            {
                index++;
                return true;
            }

            AddUnexpected(token, expectedText);
            return false;
        }

        private void AddUnexpected(LexemeEntry token, string expectedText)
        {
            if (token == null)
            {
                return;
            }

            _errors.Add(new SyntaxError(
                token.Value,
                token.Line,
                token.StartColumn,
                string.Format("Ожидалось {0}", expectedText)));
        }

        private void AddMissing(IReadOnlyList<LexemeEntry> tokens, int index, string expectedText)
        {
            int line;
            int column;

            if (index >= 0 && index < tokens.Count)
            {
                line = tokens[index].Line;
                column = tokens[index].StartColumn;
            }
            else
            {
                var lastToken = tokens[tokens.Count - 1];
                line = lastToken.Line;
                column = lastToken.EndColumn + 1;
            }

            _errors.Add(new SyntaxError("", line, column, "Ожидалось " + expectedText));
        }

        private string ConvertLexerErrorToMessage(string lexerError)
        {
            switch (lexerError)
            {
                case "missing_fraction_digits":
                    return "Ожидалась цифра после десятичной точки";
                case "integer_without_fraction":
                    return "Ожидалась дробная часть числа (формат 3.14)";
                case "unterminated_string":
                    return "Ожидалась закрывающая кавычка строки";
                case "invalid_symbol":
                    return "Неверный символ";
                default:
                    return "Неверный формат числа";
            }
        }

        private LexemeEntry CurrentLexeme()
        {
            if (_position < _lexemes.Count)
            {
                return _lexemes[_position];
            }

            return null;
        }

        private int CurrentLine()
        {
            if (_position < _lexemes.Count)
            {
                return _lexemes[_position].Line;
            }

            return 1;
        }
    }
}
