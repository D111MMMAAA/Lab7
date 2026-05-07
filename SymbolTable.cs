using System;
using System.Collections.Generic;

namespace TextEditor
{
    public sealed class SymbolInfo
    {
        public SymbolInfo(string name, string typeName, double? numericValue, int declarationLine, int declarationColumn)
        {
            Name = name ?? string.Empty;
            TypeName = typeName ?? string.Empty;
            NumericValue = numericValue;
            DeclarationLine = declarationLine;
            DeclarationColumn = declarationColumn;
        }

        public string Name { get; private set; }
        public string TypeName { get; private set; }
        public double? NumericValue { get; private set; }
        public int DeclarationLine { get; private set; }
        public int DeclarationColumn { get; private set; }
    }

    public sealed class SymbolTable
    {
        private readonly Dictionary<string, SymbolInfo> _symbols =
            new Dictionary<string, SymbolInfo>(StringComparer.Ordinal);

        public bool TryDeclare(SymbolInfo symbol)
        {
            if (symbol == null || string.IsNullOrWhiteSpace(symbol.Name))
            {
                return false;
            }

            if (_symbols.ContainsKey(symbol.Name))
            {
                return false;
            }

            _symbols[symbol.Name] = symbol;
            return true;
        }

        public SymbolInfo Lookup(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            SymbolInfo symbol;
            return _symbols.TryGetValue(name, out symbol) ? symbol : null;
        }

        public bool IsDeclared(string name)
        {
            return Lookup(name) != null;
        }
    }
}
