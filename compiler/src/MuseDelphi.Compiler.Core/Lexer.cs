using System;
using System.Collections.Generic;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    public enum TokenKind
    {
        Ident,
        Number,
        StringLiteral,
        Symbol,
        Directive,
        Eof
    }

    public class Token
    {
        public TokenKind Kind;
        public string Text = "";
        public int Line;
        public int Column;

        public bool IsKeyword(string keyword)
        {
            return Kind == TokenKind.Ident &&
                string.Equals(Text, keyword, StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString()
        {
            return Kind + " '" + Text + "' (" + Line + ":" + Column + ")";
        }
    }

    /// <summary>Hand-written lexer for the Object Pascal subset.</summary>
    public static class Lexer
    {
        public static List<Token> Tokenize(string source)
        {
            var tokens = new List<Token>();
            int i = 0, line = 1, col = 1;
            int n = source.Length;

            Func<char> peek = delegate { return i < n ? source[i] : '\0'; };
            Func<char> peek2 = delegate { return i + 1 < n ? source[i + 1] : '\0'; };
            Action advance = delegate
            {
                if (i >= n) return;
                if (source[i] == '\n') { line++; col = 1; }
                else col++;
                i++;
            };

            while (i < n)
            {
                char c = peek();
                if (char.IsWhiteSpace(c)) { advance(); continue; }

                int startLine = line, startCol = col;

                // Comments and directives
                if (c == '{')
                {
                    bool directive = peek2() == '$';
                    var sb = new StringBuilder();
                    advance(); // {
                    if (directive) advance(); // $
                    while (i < n && peek() != '}')
                    {
                        sb.Append(peek());
                        advance();
                    }
                    if (i < n) advance(); // }
                    if (directive)
                        tokens.Add(new Token { Kind = TokenKind.Directive, Text = sb.ToString().Trim(), Line = startLine, Column = startCol });
                    continue;
                }
                if (c == '(' && peek2() == '*')
                {
                    advance(); advance();
                    while (i < n && !(peek() == '*' && peek2() == ')')) advance();
                    if (i < n) { advance(); advance(); }
                    continue;
                }
                if (c == '/' && peek2() == '/')
                {
                    while (i < n && peek() != '\n') advance();
                    continue;
                }

                // String literal, with '' escape and #nn character codes.
                // Adjacent parts ('a'#13'b') are combined into one token.
                if (c == '\'' || (c == '#' && char.IsDigit(peek2())))
                {
                    var sb = new StringBuilder();
                    while (i < n)
                    {
                        if (peek() == '\'')
                        {
                            advance(); // opening '
                            while (i < n)
                            {
                                if (peek() == '\'')
                                {
                                    if (peek2() == '\'') { sb.Append('\''); advance(); advance(); }
                                    else { advance(); break; }
                                }
                                else { sb.Append(peek()); advance(); }
                            }
                        }
                        else if (peek() == '#' && char.IsDigit(peek2()))
                        {
                            advance(); // #
                            int code = 0;
                            while (i < n && char.IsDigit(peek()))
                            {
                                code = code * 10 + (peek() - '0');
                                advance();
                            }
                            sb.Append((char)code);
                        }
                        else break;
                    }
                    tokens.Add(new Token { Kind = TokenKind.StringLiteral, Text = sb.ToString(), Line = startLine, Column = startCol });
                    continue;
                }

                // Numbers (including $hex)
                if (char.IsDigit(c) || (c == '$' && IsHex(peek2())))
                {
                    var sb = new StringBuilder();
                    if (c == '$')
                    {
                        sb.Append(c); advance();
                        while (i < n && IsHex(peek())) { sb.Append(peek()); advance(); }
                    }
                    else
                    {
                        while (i < n && char.IsDigit(peek())) { sb.Append(peek()); advance(); }
                        if (peek() == '.' && char.IsDigit(peek2()))
                        {
                            sb.Append('.'); advance();
                            while (i < n && char.IsDigit(peek())) { sb.Append(peek()); advance(); }
                        }
                        if (peek() == 'e' || peek() == 'E')
                        {
                            sb.Append(peek()); advance();
                            if (peek() == '+' || peek() == '-') { sb.Append(peek()); advance(); }
                            while (i < n && char.IsDigit(peek())) { sb.Append(peek()); advance(); }
                        }
                    }
                    tokens.Add(new Token { Kind = TokenKind.Number, Text = sb.ToString(), Line = startLine, Column = startCol });
                    continue;
                }

                // Identifiers / keywords
                if (char.IsLetter(c) || c == '_')
                {
                    var sb = new StringBuilder();
                    while (i < n && (char.IsLetterOrDigit(peek()) || peek() == '_'))
                    {
                        sb.Append(peek()); advance();
                    }
                    tokens.Add(new Token { Kind = TokenKind.Ident, Text = sb.ToString(), Line = startLine, Column = startCol });
                    continue;
                }

                // Symbols
                string two = "" + c + peek2();
                if (two == ":=" || two == "<=" || two == ">=" || two == "<>" || two == "..")
                {
                    advance(); advance();
                    tokens.Add(new Token { Kind = TokenKind.Symbol, Text = two, Line = startLine, Column = startCol });
                    continue;
                }
                advance();
                tokens.Add(new Token { Kind = TokenKind.Symbol, Text = c.ToString(), Line = startLine, Column = startCol });
            }

            tokens.Add(new Token { Kind = TokenKind.Eof, Text = "", Line = line, Column = col });
            return tokens;
        }

        private static bool IsHex(char c)
        {
            return char.IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }
    }
}
