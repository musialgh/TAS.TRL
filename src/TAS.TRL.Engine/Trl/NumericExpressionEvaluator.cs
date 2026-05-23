namespace TAS.TRL.Engine.Trl;

internal static class NumericExpressionEvaluator
{
    public static decimal Evaluate(string expression, IReadOnlyDictionary<string, decimal> variables)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            throw new ArgumentException("Expression is required.", nameof(expression));
        }

        var parser = new Parser(expression, variables);
        var result = parser.ParseExpression();
        parser.ExpectEnd();
        return result;
    }

    private sealed class Parser
    {
        private readonly string _expression;
        private readonly IReadOnlyDictionary<string, decimal> _variables;
        private int _position;

        public Parser(string expression, IReadOnlyDictionary<string, decimal> variables)
        {
            _expression = expression;
            _variables = variables;
        }

        public decimal ParseExpression()
        {
            var value = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (TryRead('+'))
                {
                    value += ParseTerm();
                    continue;
                }

                if (TryRead('-'))
                {
                    value -= ParseTerm();
                    continue;
                }

                return value;
            }
        }

        public void ExpectEnd()
        {
            SkipWhitespace();
            if (_position != _expression.Length)
            {
                throw new FormatException($"Unexpected token at position {_position} in expression '{_expression}'.");
            }
        }

        private decimal ParseTerm()
        {
            var value = ParseFactor();
            while (true)
            {
                SkipWhitespace();
                if (TryRead('*'))
                {
                    value *= ParseFactor();
                    continue;
                }

                if (TryRead('/'))
                {
                    value /= ParseFactor();
                    continue;
                }

                return value;
            }
        }

        private decimal ParseFactor()
        {
            SkipWhitespace();
            if (TryRead('+'))
            {
                return ParseFactor();
            }

            if (TryRead('-'))
            {
                return -ParseFactor();
            }

            if (TryRead('('))
            {
                var value = ParseExpression();
                ReadRequired(')');
                return value;
            }

            if (char.IsDigit(Current))
            {
                return ParseNumber();
            }

            if (char.IsLetter(Current) || Current == '_')
            {
                var identifier = ParseIdentifier();
                SkipWhitespace();
                if (TryRead('('))
                {
                    var argument = ParseExpression();
                    ReadRequired(')');
                    return identifier switch
                    {
                        "ceil" => Math.Ceiling(argument),
                        "floor" => Math.Floor(argument),
                        _ => throw new FormatException($"Unknown function '{identifier}' in expression '{_expression}'.")
                    };
                }

                if (!_variables.TryGetValue(identifier, out var variableValue))
                {
                    throw new FormatException($"Unknown variable '{identifier}' in expression '{_expression}'.");
                }

                return variableValue;
            }

            throw new FormatException($"Unexpected token at position {_position} in expression '{_expression}'.");
        }

        private decimal ParseNumber()
        {
            var start = _position;
            while (char.IsDigit(Current) || Current == '.')
            {
                _position++;
            }

            var value = _expression[start.._position];
            return decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private string ParseIdentifier()
        {
            var start = _position;
            while (char.IsLetterOrDigit(Current) || Current == '_')
            {
                _position++;
            }

            return _expression[start.._position];
        }

        private char Current => _position < _expression.Length ? _expression[_position] : '\0';

        private bool TryRead(char expected)
        {
            if (Current != expected)
            {
                return false;
            }

            _position++;
            return true;
        }

        private void ReadRequired(char expected)
        {
            SkipWhitespace();
            if (!TryRead(expected))
            {
                throw new FormatException($"Expected '{expected}' at position {_position} in expression '{_expression}'.");
            }
        }

        private void SkipWhitespace()
        {
            while (char.IsWhiteSpace(Current))
            {
                _position++;
            }
        }
    }
}
