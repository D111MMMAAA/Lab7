namespace TextEditor
{
    public sealed class SemanticError
    {
        public SemanticError(string fragment, int line, int column, string description)
        {
            Fragment = fragment ?? string.Empty;
            Line = line;
            Column = column;
            Description = description ?? string.Empty;
        }

        public string Fragment { get; private set; }
        public int Line { get; private set; }
        public int Column { get; private set; }
        public string Description { get; private set; }

        public override string ToString()
        {
            return string.Format("строка {0}, символ {1}: {2}", Line, Column, Description);
        }
    }
}
