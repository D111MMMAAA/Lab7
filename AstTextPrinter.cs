using System.Collections.Generic;
using System.Text;

namespace TextEditor
{
    public static class AstTextPrinter
    {
        public static string Print(AstNode root)
        {
            if (root == null)
            {
                return "(AST отсутствует)";
            }

            var builder = new StringBuilder();
            AppendNode(builder, root, string.Empty, true, true);
            return builder.ToString().TrimEnd();
        }

        private static void AppendNode(StringBuilder builder, AstNode node, string indent, bool isLast, bool isRoot)
        {
            if (node == null)
            {
                return;
            }

            if (isRoot)
            {
                builder.AppendLine(node.GetDisplayText());
            }
            else
            {
                builder.Append(indent);
                builder.Append(isLast ? "└── " : "├── ");
                builder.AppendLine(node.GetDisplayText());
            }

            IReadOnlyList<AstNode> children = node.Children;
            if (children == null || children.Count == 0)
            {
                return;
            }

            string nextIndent = isRoot ? string.Empty : indent + (isLast ? "    " : "│   ");
            for (int i = 0; i < children.Count; i++)
            {
                bool childIsLast = i == children.Count - 1;
                AppendNode(builder, children[i], nextIndent, childIsLast, false);
            }
        }
    }
}
