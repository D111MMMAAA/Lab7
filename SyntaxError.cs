using System;

namespace TextEditor
{
    /// <summary>
    /// Класс для представления синтаксической ошибки
    /// </summary>
    public sealed class SyntaxError
    {
        public string Fragment { get; set; }
        public int Line { get; set; }
        public int Column { get; set; }
        public string Description { get; set; }

        public SyntaxError(string fragment, int line, int column, string description)
        {
            Fragment = fragment;
            Line = line;
            Column = column;
            Description = description;
        }

        public override string ToString()
        {
            return "Строка " + Line + ", позиция " + Column + ": " + Description + " (фрагмент: '" + Fragment + "')";
        }
    }
}
