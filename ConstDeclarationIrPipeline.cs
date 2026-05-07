using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TextEditor
{
    public enum TacOperation
    {
        LoadConst,
        Move,
        Add,
        Subtract,
        Multiply,
        Divide
    }

    public sealed class TacOperand
    {
        private TacOperand(string name, double? constantValue, bool isConstant)
        {
            Name = name ?? string.Empty;
            ConstantValue = constantValue;
            IsConstant = isConstant;
        }

        public string Name { get; private set; }
        public double? ConstantValue { get; private set; }
        public bool IsConstant { get; private set; }

        public static TacOperand Constant(double value)
        {
            return new TacOperand(string.Empty, value, true);
        }

        public static TacOperand Variable(string name)
        {
            return new TacOperand(name, null, false);
        }

        public TacOperand Clone()
        {
            return IsConstant ? Constant(ConstantValue ?? 0) : Variable(Name);
        }

        public override string ToString()
        {
            return IsConstant
                ? FormatDouble(ConstantValue ?? 0)
                : Name;
        }

        private static string FormatDouble(double value)
        {
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }
    }

    public sealed class TacInstruction
    {
        public TacOperation Operation { get; set; }
        public string Result { get; set; }
        public TacOperand Left { get; set; }
        public TacOperand Right { get; set; }

        public TacInstruction Clone()
        {
            return new TacInstruction
            {
                Operation = Operation,
                Result = Result ?? string.Empty,
                Left = Left != null ? Left.Clone() : null,
                Right = Right != null ? Right.Clone() : null
            };
        }
    }

    public sealed class IrOptimizationDemo
    {
        public string Title { get; set; }
        public List<TacInstruction> Input { get; set; }
        public List<TacInstruction> Output { get; set; }
    }

    public sealed class ConstDeclarationIrAnalysisReport
    {
        public string DeclarationName { get; set; }
        public List<TacInstruction> InitialIr { get; set; }
        public List<TacInstruction> AfterConstantFolding { get; set; }
        public List<TacInstruction> AfterAlgebraicSimplification { get; set; }
    }

    public static class ConstDeclarationIrPipeline
    {
        public static IReadOnlyList<ConstDeclarationIrAnalysisReport> BuildReports(ProgramNode programNode)
        {
            var reports = new List<ConstDeclarationIrAnalysisReport>();
            if (programNode == null || programNode.Declarations == null)
            {
                return reports;
            }

            foreach (var declaration in programNode.Declarations)
            {
                if (declaration == null)
                {
                    continue;
                }

                List<TacInstruction> initial = GenerateIr(declaration);
                List<TacInstruction> afterFolding = ApplyConstantFolding(initial);
                List<TacInstruction> afterSimplification = ApplyAlgebraicSimplification(afterFolding);

                reports.Add(new ConstDeclarationIrAnalysisReport
                {
                    DeclarationName = declaration.Name,
                    InitialIr = initial,
                    AfterConstantFolding = afterFolding,
                    AfterAlgebraicSimplification = afterSimplification
                });
            }

            return reports;
        }

        public static IReadOnlyList<IrOptimizationDemo> BuildOptimizationDemos()
        {
            var demos = new List<IrOptimizationDemo>();

            var constExprDeclaration = new ConstDeclNode(
                "pi",
                new[] { "const" },
                new TypeNode("double", 1, 7),
                new BinaryExpressionNode(
                    BinaryOperatorKind.Add,
                    new DoubleLiteralNode("3.0", 3.0, 1, 19),
                    new DoubleLiteralNode("0.1415", 0.1415, 1, 25),
                    1,
                    23),
                1,
                14);

            List<TacInstruction> constantFoldingInput = GenerateIr(constExprDeclaration);
            List<TacInstruction> constantFoldingOutput = ApplyConstantFolding(constantFoldingInput);

            demos.Add(new IrOptimizationDemo
            {
                Title = "Оптимизация 1: свертка констант",
                Input = constantFoldingInput,
                Output = constantFoldingOutput
            });

            var simplifyDeclaration = new ConstDeclNode(
                "radius",
                new[] { "const" },
                new TypeNode("double", 1, 7),
                new BinaryExpressionNode(
                    BinaryOperatorKind.Multiply,
                    new BinaryExpressionNode(
                        BinaryOperatorKind.Add,
                        new IdentifierNode("baseRadius", "double", 1, 22),
                        new DoubleLiteralNode("0.0", 0.0, 1, 35),
                        1,
                        33),
                    new DoubleLiteralNode("1.0", 1.0, 1, 42),
                    1,
                    40),
                1,
                14);

            List<TacInstruction> simplifyInput = GenerateIr(simplifyDeclaration);
            List<TacInstruction> simplifyOutput = ApplyAlgebraicSimplification(simplifyInput);

            demos.Add(new IrOptimizationDemo
            {
                Title = "Оптимизация 2: алгебраическое упрощение",
                Input = simplifyInput,
                Output = simplifyOutput
            });

            return demos;
        }

        public static List<string> FormatInstructions(IReadOnlyList<TacInstruction> instructions)
        {
            var lines = new List<string>();
            if (instructions == null || instructions.Count == 0)
            {
                lines.Add("(empty)");
                return lines;
            }

            foreach (var instruction in instructions)
            {
                lines.Add(FormatInstruction(instruction));
            }

            return lines;
        }

        public static string FormatInstruction(TacInstruction instruction)
        {
            if (instruction == null)
            {
                return string.Empty;
            }

            switch (instruction.Operation)
            {
                case TacOperation.LoadConst:
                    return string.Format(
                        "{0} = const {1}",
                        instruction.Result,
                        instruction.Left != null ? instruction.Left : TacOperand.Constant(0));
                case TacOperation.Move:
                    return string.Format(
                        "{0} = {1}",
                        instruction.Result,
                        instruction.Left != null ? instruction.Left : TacOperand.Variable("?"));
                case TacOperation.Add:
                    return FormatBinary("add", instruction);
                case TacOperation.Subtract:
                    return FormatBinary("sub", instruction);
                case TacOperation.Multiply:
                    return FormatBinary("mul", instruction);
                case TacOperation.Divide:
                    return FormatBinary("div", instruction);
                default:
                    return string.Format("{0} = ?", instruction.Result);
            }
        }

        public static List<TacInstruction> GenerateIr(ConstDeclNode declaration)
        {
            var instructions = new List<TacInstruction>();
            if (declaration == null || declaration.Value == null)
            {
                return instructions;
            }

            int tempCounter = 0;
            TacOperand value = EmitExpression(declaration.Value, instructions, ref tempCounter);
            if (value == null)
            {
                return instructions;
            }

            if (value.IsConstant)
            {
                instructions.Add(new TacInstruction
                {
                    Operation = TacOperation.LoadConst,
                    Result = declaration.Name,
                    Left = value
                });
            }
            else
            {
                instructions.Add(new TacInstruction
                {
                    Operation = TacOperation.Move,
                    Result = declaration.Name,
                    Left = value
                });
            }

            return instructions;
        }

        public static List<TacInstruction> ApplyConstantFolding(IReadOnlyList<TacInstruction> input)
        {
            var output = new List<TacInstruction>();
            var knownConstants = new Dictionary<string, double>(StringComparer.Ordinal);

            foreach (var original in CloneInstructions(input))
            {
                var instruction = original.Clone();
                instruction.Left = ReplaceConstantOperand(instruction.Left, knownConstants);
                instruction.Right = ReplaceConstantOperand(instruction.Right, knownConstants);

                if (instruction.Operation == TacOperation.LoadConst)
                {
                    knownConstants[instruction.Result] = instruction.Left != null
                        ? instruction.Left.ConstantValue ?? 0
                        : 0;
                    output.Add(instruction);
                    continue;
                }

                if (instruction.Operation == TacOperation.Move)
                {
                    if (instruction.Left != null && instruction.Left.IsConstant)
                    {
                        output.Add(new TacInstruction
                        {
                            Operation = TacOperation.LoadConst,
                            Result = instruction.Result,
                            Left = TacOperand.Constant(instruction.Left.ConstantValue ?? 0)
                        });
                        knownConstants[instruction.Result] = instruction.Left.ConstantValue ?? 0;
                    }
                    else
                    {
                        knownConstants.Remove(instruction.Result);
                        output.Add(instruction);
                    }

                    continue;
                }

                if (IsBinary(instruction.Operation) &&
                    instruction.Left != null &&
                    instruction.Right != null &&
                    instruction.Left.IsConstant &&
                    instruction.Right.IsConstant)
                {
                    double folded = EvaluateBinary(
                        instruction.Operation,
                        instruction.Left.ConstantValue ?? 0,
                        instruction.Right.ConstantValue ?? 0);

                    output.Add(new TacInstruction
                    {
                        Operation = TacOperation.LoadConst,
                        Result = instruction.Result,
                        Left = TacOperand.Constant(folded)
                    });
                    knownConstants[instruction.Result] = folded;
                    continue;
                }

                knownConstants.Remove(instruction.Result);
                output.Add(instruction);
            }

            return RemoveDeadTemporaryAssignments(output);
        }

        public static List<TacInstruction> ApplyAlgebraicSimplification(IReadOnlyList<TacInstruction> input)
        {
            var simplified = new List<TacInstruction>();
            foreach (var source in CloneInstructions(input))
            {
                var instruction = source.Clone();

                if (instruction.Operation == TacOperation.Add &&
                    IsConstant(instruction.Right, 0))
                {
                    instruction.Operation = TacOperation.Move;
                    instruction.Right = null;
                }
                else if (instruction.Operation == TacOperation.Add &&
                         IsConstant(instruction.Left, 0))
                {
                    instruction.Operation = TacOperation.Move;
                    instruction.Left = instruction.Right;
                    instruction.Right = null;
                }
                else if (instruction.Operation == TacOperation.Subtract &&
                         IsConstant(instruction.Right, 0))
                {
                    instruction.Operation = TacOperation.Move;
                    instruction.Right = null;
                }
                else if (instruction.Operation == TacOperation.Multiply &&
                         (IsConstant(instruction.Left, 0) || IsConstant(instruction.Right, 0)))
                {
                    instruction.Operation = TacOperation.LoadConst;
                    instruction.Left = TacOperand.Constant(0);
                    instruction.Right = null;
                }
                else if (instruction.Operation == TacOperation.Multiply &&
                         IsConstant(instruction.Right, 1))
                {
                    instruction.Operation = TacOperation.Move;
                    instruction.Right = null;
                }
                else if (instruction.Operation == TacOperation.Multiply &&
                         IsConstant(instruction.Left, 1))
                {
                    instruction.Operation = TacOperation.Move;
                    instruction.Left = instruction.Right;
                    instruction.Right = null;
                }
                else if (instruction.Operation == TacOperation.Divide &&
                         IsConstant(instruction.Right, 1))
                {
                    instruction.Operation = TacOperation.Move;
                    instruction.Right = null;
                }

                simplified.Add(instruction);
            }

            simplified = PropagateCopyTemporaries(simplified);
            simplified = RemoveDeadTemporaryAssignments(simplified);
            return simplified;
        }

        private static TacOperand EmitExpression(
            ExpressionNode expression,
            List<TacInstruction> instructions,
            ref int tempCounter)
        {
            if (expression == null)
            {
                return null;
            }

            var doubleLiteral = expression as DoubleLiteralNode;
            if (doubleLiteral != null)
            {
                return TacOperand.Constant(doubleLiteral.Value);
            }

            var integerLiteral = expression as IntegerLiteralNode;
            if (integerLiteral != null)
            {
                if (double.TryParse(
                    integerLiteral.SourceText,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out double value))
                {
                    return TacOperand.Constant(value);
                }

                return TacOperand.Constant(0);
            }

            var identifier = expression as IdentifierNode;
            if (identifier != null)
            {
                return TacOperand.Variable(identifier.Name);
            }

            var binary = expression as BinaryExpressionNode;
            if (binary != null)
            {
                TacOperand left = EmitExpression(binary.Left, instructions, ref tempCounter);
                TacOperand right = EmitExpression(binary.Right, instructions, ref tempCounter);

                string resultTemp = NewTemp(ref tempCounter);
                instructions.Add(new TacInstruction
                {
                    Operation = ConvertOperation(binary.OperatorKind),
                    Result = resultTemp,
                    Left = left,
                    Right = right
                });

                return TacOperand.Variable(resultTemp);
            }

            return TacOperand.Variable("unknown");
        }

        private static TacOperation ConvertOperation(BinaryOperatorKind kind)
        {
            switch (kind)
            {
                case BinaryOperatorKind.Add:
                    return TacOperation.Add;
                case BinaryOperatorKind.Subtract:
                    return TacOperation.Subtract;
                case BinaryOperatorKind.Multiply:
                    return TacOperation.Multiply;
                case BinaryOperatorKind.Divide:
                    return TacOperation.Divide;
                default:
                    return TacOperation.Add;
            }
        }

        private static TacOperand ReplaceConstantOperand(TacOperand operand, IDictionary<string, double> knownConstants)
        {
            if (operand == null || operand.IsConstant)
            {
                return operand;
            }

            if (knownConstants != null && knownConstants.TryGetValue(operand.Name, out double value))
            {
                return TacOperand.Constant(value);
            }

            return operand;
        }

        private static List<TacInstruction> PropagateCopyTemporaries(IReadOnlyList<TacInstruction> input)
        {
            var instructions = CloneInstructions(input);
            bool changed;

            do
            {
                changed = false;
                var useCounts = BuildUseCount(instructions);

                for (int i = 0; i < instructions.Count; i++)
                {
                    TacInstruction instruction = instructions[i];
                    if (instruction == null ||
                        instruction.Operation != TacOperation.Move ||
                        string.IsNullOrWhiteSpace(instruction.Result) ||
                        !IsTemporary(instruction.Result))
                    {
                        continue;
                    }

                    if (instruction.Left == null)
                    {
                        continue;
                    }

                    if (!useCounts.TryGetValue(instruction.Result, out int uses) || uses <= 0)
                    {
                        instructions.RemoveAt(i);
                        changed = true;
                        break;
                    }

                    for (int j = i + 1; j < instructions.Count; j++)
                    {
                        instructions[j].Left = ReplaceOperand(instructions[j].Left, instruction.Result, instruction.Left);
                        instructions[j].Right = ReplaceOperand(instructions[j].Right, instruction.Result, instruction.Left);
                    }

                    instructions.RemoveAt(i);
                    changed = true;
                    break;
                }
            } while (changed);

            return instructions;
        }

        private static Dictionary<string, int> BuildUseCount(IReadOnlyList<TacInstruction> instructions)
        {
            var useCount = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var instruction in instructions)
            {
                CountOperandUse(instruction.Left, useCount);
                CountOperandUse(instruction.Right, useCount);
            }

            return useCount;
        }

        private static void CountOperandUse(TacOperand operand, IDictionary<string, int> useCount)
        {
            if (operand == null || operand.IsConstant || string.IsNullOrWhiteSpace(operand.Name))
            {
                return;
            }

            if (useCount.ContainsKey(operand.Name))
            {
                useCount[operand.Name]++;
            }
            else
            {
                useCount[operand.Name] = 1;
            }
        }

        private static TacOperand ReplaceOperand(TacOperand target, string oldName, TacOperand replacement)
        {
            if (target == null || target.IsConstant || replacement == null)
            {
                return target;
            }

            if (string.Equals(target.Name, oldName, StringComparison.Ordinal))
            {
                return replacement.Clone();
            }

            return target;
        }

        private static List<TacInstruction> RemoveDeadTemporaryAssignments(IReadOnlyList<TacInstruction> input)
        {
            var instructions = CloneInstructions(input);
            bool removed;
            do
            {
                removed = false;
                var used = CollectUsedNames(instructions);
                for (int i = instructions.Count - 1; i >= 0; i--)
                {
                    var instruction = instructions[i];
                    if (instruction == null || !IsTemporary(instruction.Result))
                    {
                        continue;
                    }

                    if (!used.Contains(instruction.Result))
                    {
                        instructions.RemoveAt(i);
                        removed = true;
                    }
                }
            } while (removed);

            return instructions;
        }

        private static HashSet<string> CollectUsedNames(IReadOnlyList<TacInstruction> instructions)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var instruction in instructions)
            {
                AddNameIfNeeded(used, instruction.Left);
                AddNameIfNeeded(used, instruction.Right);
            }

            return used;
        }

        private static void AddNameIfNeeded(ISet<string> set, TacOperand operand)
        {
            if (operand == null || operand.IsConstant || string.IsNullOrWhiteSpace(operand.Name))
            {
                return;
            }

            set.Add(operand.Name);
        }

        private static bool IsTemporary(string name)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                   name.Length > 1 &&
                   name[0] == 't' &&
                   char.IsDigit(name[1]);
        }

        private static bool IsBinary(TacOperation operation)
        {
            return operation == TacOperation.Add ||
                   operation == TacOperation.Subtract ||
                   operation == TacOperation.Multiply ||
                   operation == TacOperation.Divide;
        }

        private static bool IsConstant(TacOperand operand, double value)
        {
            if (operand == null || !operand.IsConstant || !operand.ConstantValue.HasValue)
            {
                return false;
            }

            return Math.Abs((operand.ConstantValue.Value) - value) < 1e-12;
        }

        private static double EvaluateBinary(TacOperation operation, double left, double right)
        {
            switch (operation)
            {
                case TacOperation.Add:
                    return left + right;
                case TacOperation.Subtract:
                    return left - right;
                case TacOperation.Multiply:
                    return left * right;
                case TacOperation.Divide:
                    return right == 0 ? double.PositiveInfinity : left / right;
                default:
                    return left;
            }
        }

        private static List<TacInstruction> CloneInstructions(IReadOnlyList<TacInstruction> input)
        {
            var cloned = new List<TacInstruction>();
            if (input == null)
            {
                return cloned;
            }

            foreach (var instruction in input)
            {
                if (instruction != null)
                {
                    cloned.Add(instruction.Clone());
                }
            }

            return cloned;
        }

        private static string NewTemp(ref int counter)
        {
            counter++;
            return "t" + counter.ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatBinary(string operationName, TacInstruction instruction)
        {
            return string.Format(
                "{0} = {1} {2}, {3}",
                instruction.Result,
                operationName,
                instruction.Left != null ? instruction.Left : TacOperand.Variable("?"),
                instruction.Right != null ? instruction.Right : TacOperand.Variable("?"));
        }
    }
}
