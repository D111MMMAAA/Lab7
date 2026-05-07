using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TextEditor
{
    public sealed class AstGraphWindow : Window
    {
        private const double NodeWidth = 220;
        private const double NodeHeight = 62;
        private const double HorizontalGap = 30;
        private const double VerticalGap = 80;
        private const double CanvasPadding = 30;

        private readonly Canvas _canvas;

        public AstGraphWindow(AstNode root)
        {
            Title = "AST";
            Width = 1200;
            Height = 700;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Brushes.White;

            _canvas = new Canvas
            {
                Background = Brushes.White
            };

            Content = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _canvas
            };

            RenderTree(root);
        }

        private void RenderTree(AstNode root)
        {
            _canvas.Children.Clear();

            if (root == null)
            {
                var text = new TextBlock
                {
                    Text = "AST отсутствует",
                    Margin = new Thickness(20),
                    FontSize = 16
                };
                _canvas.Children.Add(text);
                return;
            }

            var widthMap = new Dictionary<AstNode, double>();
            double totalWidth = MeasureSubtreeWidth(root, widthMap);
            var positions = new Dictionary<AstNode, Point>();
            ArrangeSubtree(root, CanvasPadding, CanvasPadding, widthMap, positions);

            int depth = GetDepth(root);
            _canvas.Width = Math.Max(900, totalWidth + CanvasPadding * 2);
            _canvas.Height = Math.Max(500, CanvasPadding * 2 + depth * (NodeHeight + VerticalGap));

            DrawEdges(root, positions);
            DrawNodes(root, positions);
        }

        private static double MeasureSubtreeWidth(AstNode node, IDictionary<AstNode, double> widthMap)
        {
            if (node == null)
            {
                return 0;
            }

            IReadOnlyList<AstNode> children = node.Children;
            if (children == null || children.Count == 0)
            {
                widthMap[node] = NodeWidth;
                return NodeWidth;
            }

            double childrenWidth = 0;
            for (int i = 0; i < children.Count; i++)
            {
                childrenWidth += MeasureSubtreeWidth(children[i], widthMap);
                if (i < children.Count - 1)
                {
                    childrenWidth += HorizontalGap;
                }
            }

            double subtreeWidth = Math.Max(NodeWidth, childrenWidth);
            widthMap[node] = subtreeWidth;
            return subtreeWidth;
        }

        private static void ArrangeSubtree(
            AstNode node,
            double left,
            double top,
            IReadOnlyDictionary<AstNode, double> widthMap,
            IDictionary<AstNode, Point> positions)
        {
            if (node == null)
            {
                return;
            }

            double subtreeWidth = widthMap[node];
            double nodeLeft = left + (subtreeWidth - NodeWidth) / 2;
            positions[node] = new Point(nodeLeft, top);

            IReadOnlyList<AstNode> children = node.Children;
            if (children == null || children.Count == 0)
            {
                return;
            }

            double totalChildrenWidth = 0;
            for (int i = 0; i < children.Count; i++)
            {
                totalChildrenWidth += widthMap[children[i]];
                if (i < children.Count - 1)
                {
                    totalChildrenWidth += HorizontalGap;
                }
            }

            double childLeft = left + (subtreeWidth - totalChildrenWidth) / 2;
            for (int i = 0; i < children.Count; i++)
            {
                AstNode child = children[i];
                ArrangeSubtree(child, childLeft, top + NodeHeight + VerticalGap, widthMap, positions);
                childLeft += widthMap[child] + HorizontalGap;
            }
        }

        private void DrawEdges(AstNode node, IReadOnlyDictionary<AstNode, Point> positions)
        {
            if (node == null)
            {
                return;
            }

            IReadOnlyList<AstNode> children = node.Children;
            if (children == null || children.Count == 0)
            {
                return;
            }

            Point parentTopLeft = positions[node];
            double parentX = parentTopLeft.X + NodeWidth / 2;
            double parentY = parentTopLeft.Y + NodeHeight;

            foreach (AstNode child in children)
            {
                Point childTopLeft = positions[child];
                double childX = childTopLeft.X + NodeWidth / 2;
                double childY = childTopLeft.Y;

                var line = new Line
                {
                    X1 = parentX,
                    Y1 = parentY,
                    X2 = childX,
                    Y2 = childY,
                    Stroke = Brushes.SlateGray,
                    StrokeThickness = 1.5
                };

                _canvas.Children.Add(line);
                DrawEdges(child, positions);
            }
        }

        private void DrawNodes(AstNode node, IReadOnlyDictionary<AstNode, Point> positions)
        {
            if (node == null)
            {
                return;
            }

            DrawSingleNode(node, positions[node]);

            IReadOnlyList<AstNode> children = node.Children;
            if (children == null || children.Count == 0)
            {
                return;
            }

            foreach (AstNode child in children)
            {
                DrawNodes(child, positions);
            }
        }

        private void DrawSingleNode(AstNode node, Point topLeft)
        {
            var border = new Border
            {
                Width = NodeWidth,
                Height = NodeHeight,
                BorderBrush = Brushes.SteelBlue,
                BorderThickness = new Thickness(1.5),
                Background = new SolidColorBrush(Color.FromRgb(240, 248, 255)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6)
            };

            border.Child = new TextBlock
            {
                Text = node.GetDisplayText(),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = Brushes.Black
            };

            Canvas.SetLeft(border, topLeft.X);
            Canvas.SetTop(border, topLeft.Y);
            _canvas.Children.Add(border);
        }

        private static int GetDepth(AstNode node)
        {
            if (node == null)
            {
                return 0;
            }

            IReadOnlyList<AstNode> children = node.Children;
            if (children == null || children.Count == 0)
            {
                return 1;
            }

            int maxDepth = 0;
            foreach (AstNode child in children)
            {
                maxDepth = Math.Max(maxDepth, GetDepth(child));
            }

            return maxDepth + 1;
        }
    }
}
