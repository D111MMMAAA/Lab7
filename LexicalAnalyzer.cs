using System;
using System.Collections.Generic;

namespace TextEditor
{
    public enum LexemeKind
    {
        ConstKeyword,
        DoubleKeyword,
        Identifier,
        AssignmentOperator,
        PlusOperator,
        MinusOperator,
        MultiplyOperator,
        DivideOperator,
        LeftParenthesis,
        RightParenthesis,
        Whitespace,
        FloatingPointNumber,
        IntegerNumber,
        StringLiteral,
        Semicolon,
        Error
    }

    public sealed class LexemeEntry
    {
        public int Code { get; set; }
        public LexemeKind Kind { get; set; }
        public string Value { get; set; }
        public int Line { get; set; }
        public int StartColumn { get; set; }
        public int EndColumn { get; set; }
        public string ErrorMessage { get; set; }

        public bool IsError
        {
            get { return Kind == LexemeKind.Error; }
        }
    }

    public sealed class LexicalAnalysisResult
    {
        public List<LexemeEntry> Entries { get; set; }
        
        public LexicalAnalysisResult()
        {
            Entries = new List<LexemeEntry>();
        }
    }

    public sealed class LexicalAnalyzer
    {
        private const int ConstKeywordCode = 1;
        private const int DoubleKeywordCode = 2;
        private const int IdentifierCode = 3;
        private const int AssignmentOperatorCode = 4;
        private const int WhitespaceCode = 5;
        private const int FloatingPointCode = 6;
        private const int SemicolonCode = 7;
        private const int IntegerCode = 9;
        private const int StringLiteralCode = 10;
        private const int PlusOperatorCode = 11;
        private const int MinusOperatorCode = 12;
        private const int MultiplyOperatorCode = 13;
        private const int DivideOperatorCode = 14;
        private const int LeftParenthesisCode = 15;
        private const int RightParenthesisCode = 16;
        private const int ErrorCode = 8;

        public LexicalAnalysisResult Analyze(string text)
        {
            var result = new LexicalAnalysisResult();

            if (text == null)
            {
                return result;
            }

            int index = 0;
            int line = 1;
            int column = 1;

            while (index < text.Length)
            {
                char current = text[index];

                if (current == '\r')
                {
                    index++;
                    if (index < text.Length && text[index] == '\n')
                    {
                        index++;
                    }

                    line++;
                    column = 1;
                    continue;
                }

                if (current == '\n')
                {
                    index++;
                    line++;
                    column = 1;
                    continue;
                }

                if (current == ' ' || current == '\t')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = WhitespaceCode,
                        Kind = LexemeKind.Whitespace,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (char.IsLetter(current) || current == '_')
                {
                    int startIndex = index;
                    int startColumn = column;

                    while (index < text.Length)
                    {
                        char symbol = text[index];
                        if (!char.IsLetterOrDigit(symbol) && symbol != '_')
                        {
                            break;
                        }

                        index++;
                        column++;
                    }

                    string value = text.Substring(startIndex, index - startIndex);
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = GetIdentifierOrKeywordCode(value),
                        Kind = GetIdentifierOrKeywordKind(value),
                        Value = value,
                        Line = line,
                        StartColumn = startColumn,
                        EndColumn = column - 1
                    });

                    continue;
                }

                if (char.IsDigit(current))
                {
                    int startIndex = index;
                    int startColumn = column;

                    while (index < text.Length && char.IsDigit(text[index]))
                    {
                        index++;
                        column++;
                    }

                    bool hasDecimalPoint = index < text.Length && text[index] == '.';
                    if (hasDecimalPoint)
                    {
                        index++;
                        column++;

                        int fractionStart = index;
                        while (index < text.Length && char.IsDigit(text[index]))
                        {
                            index++;
                            column++;
                        }

                        string value = text.Substring(startIndex, index - startIndex);
                        if (index == fractionStart)
                        {
                            result.Entries.Add(new LexemeEntry
                            {
                                Code = ErrorCode,
                                Kind = LexemeKind.Error,
                                Value = value,
                                Line = line,
                                StartColumn = startColumn,
                                EndColumn = column - 1,
                                ErrorMessage = "missing_fraction_digits"
                            });
                        }
                        else
                        {
                            result.Entries.Add(new LexemeEntry
                            {
                                Code = FloatingPointCode,
                                Kind = LexemeKind.FloatingPointNumber,
                                Value = value,
                                Line = line,
                                StartColumn = startColumn,
                                EndColumn = column - 1
                            });
                        }
                    }
                    else
                    {
                        string value = text.Substring(startIndex, index - startIndex);
                        result.Entries.Add(new LexemeEntry
                        {
                            Code = IntegerCode,
                            Kind = LexemeKind.IntegerNumber,
                            Value = value,
                            Line = line,
                            StartColumn = startColumn,
                            EndColumn = column - 1
                        });
                    }

                    continue;
                }

                if (current == '"')
                {
                    int startIndex = index;
                    int startColumn = column;

                    index++;
                    column++;

                    while (index < text.Length &&
                           text[index] != '"' &&
                           text[index] != '\r' &&
                           text[index] != '\n')
                    {
                        index++;
                        column++;
                    }

                    if (index < text.Length && text[index] == '"')
                    {
                        index++;
                        column++;

                        string value = text.Substring(startIndex, index - startIndex);
                        result.Entries.Add(new LexemeEntry
                        {
                            Code = StringLiteralCode,
                            Kind = LexemeKind.StringLiteral,
                            Value = value,
                            Line = line,
                            StartColumn = startColumn,
                            EndColumn = column - 1
                        });
                    }
                    else
                    {
                        string value = text.Substring(startIndex, index - startIndex);
                        result.Entries.Add(new LexemeEntry
                        {
                            Code = ErrorCode,
                            Kind = LexemeKind.Error,
                            Value = value,
                            Line = line,
                            StartColumn = startColumn,
                            EndColumn = column - 1,
                            ErrorMessage = "unterminated_string"
                        });
                    }

                    continue;
                }

                // Обработка чисел начинающихся с точки (типа .001)
                if (current == '.')
                {
                    int startIndex = index;
                    int startColumn = column;
                    
                    // Проверяем, есть ли цифры после точки
                    if (index + 1 < text.Length && char.IsDigit(text[index + 1]))
                    {
                        index++; // пропускаем точку
                        column++;
                        
                        int fractionStart = index;
                        while (index < text.Length && char.IsDigit(text[index]))
                        {
                            index++;
                            column++;
                        }

                        string value = text.Substring(startIndex, index - startIndex);
                        result.Entries.Add(new LexemeEntry
                        {
                            Code = FloatingPointCode,
                            Kind = LexemeKind.FloatingPointNumber,
                            Value = value,
                            Line = line,
                            StartColumn = startColumn,
                            EndColumn = column - 1
                        });
                    }
                    else
                    {
                        // Точка без цифр - ошибка
                        result.Entries.Add(new LexemeEntry
                        {
                            Code = ErrorCode,
                            Kind = LexemeKind.Error,
                            Value = current.ToString(),
                            Line = line,
                            StartColumn = column,
                            EndColumn = column,
                            ErrorMessage = "missing_fraction_digits"
                        });
                        index++;
                        column++;
                    }
                    continue;
                }

                if (current == '=')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = AssignmentOperatorCode,
                        Kind = LexemeKind.AssignmentOperator,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == '+')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = PlusOperatorCode,
                        Kind = LexemeKind.PlusOperator,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == '-')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = MinusOperatorCode,
                        Kind = LexemeKind.MinusOperator,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == '*')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = MultiplyOperatorCode,
                        Kind = LexemeKind.MultiplyOperator,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == '/')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = DivideOperatorCode,
                        Kind = LexemeKind.DivideOperator,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == '(')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = LeftParenthesisCode,
                        Kind = LexemeKind.LeftParenthesis,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == ')')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = RightParenthesisCode,
                        Kind = LexemeKind.RightParenthesis,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                if (current == ';')
                {
                    result.Entries.Add(new LexemeEntry
                    {
                        Code = SemicolonCode,
                        Kind = LexemeKind.Semicolon,
                        Value = current.ToString(),
                        Line = line,
                        StartColumn = column,
                        EndColumn = column
                    });

                    index++;
                    column++;
                    continue;
                }

                result.Entries.Add(new LexemeEntry
                {
                    Code = ErrorCode,
                    Kind = LexemeKind.Error,
                    Value = current.ToString(),
                    Line = line,
                    StartColumn = column,
                    EndColumn = column,
                    ErrorMessage = "invalid_symbol"
                });

                index++;
                column++;
            }

            return result;
        }

        private int GetIdentifierOrKeywordCode(string value)
        {
            if (string.Equals(value, "const", StringComparison.Ordinal))
            {
                return ConstKeywordCode;
            }

            if (string.Equals(value, "double", StringComparison.Ordinal))
            {
                return DoubleKeywordCode;
            }

            return IdentifierCode;
        }

        private LexemeKind GetIdentifierOrKeywordKind(string value)
        {
            if (string.Equals(value, "const", StringComparison.Ordinal))
            {
                return LexemeKind.ConstKeyword;
            }

            if (string.Equals(value, "double", StringComparison.Ordinal))
            {
                return LexemeKind.DoubleKeyword;
            }

            return LexemeKind.Identifier;
        }
    }
}
