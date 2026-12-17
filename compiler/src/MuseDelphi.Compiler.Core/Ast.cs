using System.Collections.Generic;

namespace MuseDelphi.Compiler.Core
{
    public class UsesEntry
    {
        public string Name = "";
        public string Path;      // in 'Unit1.pas'
        public string FormName;  // {Form1} comment in .dpr, filled by DprModel
    }

    public class VarDecl
    {
        public List<string> Names = new List<string>();
        public string TypeName = "";
        public Expr Initializer;
    }

    public class ConstDecl
    {
        public string Name = "";
        public string TypeName; // may be null
        public Expr Value;
    }

    public class ParamDecl
    {
        public List<string> Names = new List<string>();
        public string TypeName = "";
        public bool ByRef;
        public Expr DefaultValue;
    }

    public class ProcDecl
    {
        public string Name = "";
        public string OwnerClass; // implementation: TForm1.Button1Click
        public bool IsFunction;
        public List<ParamDecl> Params = new List<ParamDecl>();
        public string ReturnType;
        public List<VarDecl> LocalVars = new List<VarDecl>();
        public List<ConstDecl> LocalConsts = new List<ConstDecl>();
        public List<Stmt> Body; // null = declaration only
    }

    public class FieldDecl
    {
        public List<string> Names = new List<string>();
        public string TypeName = "";
    }

    public class PropertyDecl
    {
        public string Name = "";
        public string TypeName = "";
        public string ReadName;  // field or method name, may be null
        public string WriteName; // field or method name, may be null
        public bool IsIndexed;   // indexed/default properties: not generated
    }

    public class ClassDecl
    {
        public string Name = "";
        public string BaseClass;
        public List<string> Interfaces = new List<string>();
        public List<FieldDecl> Fields = new List<FieldDecl>();
        public List<PropertyDecl> Properties = new List<PropertyDecl>();
        public List<ProcDecl> Methods = new List<ProcDecl>(); // signatures
    }

    public class InterfaceDecl
    {
        public string Name = "";
        public List<string> Bases = new List<string>();
        public List<ProcDecl> Methods = new List<ProcDecl>(); // signatures
        public List<PropertyDecl> Properties = new List<PropertyDecl>();
    }

    public class RecordDecl
    {
        public string Name = "";
        public List<FieldDecl> Fields = new List<FieldDecl>();
    }

    public class TypeAliasDecl
    {
        public string Name = "";
        public string TargetType = "";
    }

    public class EnumMemberDecl
    {
        public string Name = "";
        public string Value; // explicit ordinal text, may be null
    }

    public class EnumDecl
    {
        public string Name = "";
        public List<EnumMemberDecl> Members = new List<EnumMemberDecl>();
    }

    public class UnitNode
    {
        public string Name = "";
        public bool IsProgram;
        public bool IsConsole;
        public List<UsesEntry> Uses = new List<UsesEntry>();
        public List<VarDecl> Vars = new List<VarDecl>();
        public List<ConstDecl> Consts = new List<ConstDecl>();
        public List<ClassDecl> Classes = new List<ClassDecl>();
        public List<InterfaceDecl> Interfaces = new List<InterfaceDecl>();
        public List<RecordDecl> Records = new List<RecordDecl>();
        public List<TypeAliasDecl> Aliases = new List<TypeAliasDecl>();
        public List<EnumDecl> Enums = new List<EnumDecl>();
        public List<ProcDecl> Procs = new List<ProcDecl>();
        public List<Stmt> MainBody; // program begin..end, may be null
    }

    // ---- Statements ----

    public abstract class Stmt { }

    public class BlockStmt : Stmt
    {
        public List<Stmt> Statements = new List<Stmt>();
    }

    public class AssignStmt : Stmt
    {
        public Expr Target;
        public Expr Value;
    }

    public class CallStmt : Stmt
    {
        public Expr Call;
    }

    public class IfStmt : Stmt
    {
        public Expr Condition;
        public Stmt ThenBranch;
        public Stmt ElseBranch;
    }

    public class WhileStmt : Stmt
    {
        public Expr Condition;
        public Stmt Body;
    }

    public class ForStmt : Stmt
    {
        public string Variable = "";
        public Expr From;
        public Expr To;
        public bool DownTo;
        public Stmt Body;
    }

    public class RepeatStmt : Stmt
    {
        public List<Stmt> Body = new List<Stmt>();
        public Expr Condition;
    }

    public class ExceptHandler
    {
        public string VarName; // may be null: on Exception do ...
        public string TypeName = "";
        public Stmt Body;
    }

    public class TryStmt : Stmt
    {
        public List<Stmt> Body = new List<Stmt>();
        public List<ExceptHandler> Handlers = new List<ExceptHandler>();
        // Plain except body, or the else part after on-handlers.
        // Null when absent; generates catch (System.Exception).
        public List<Stmt> ElseBody;
        public List<Stmt> FinallyBody; // null for try..except
    }

    public class RaiseStmt : Stmt
    {
        public Expr Value; // null = raise; (rethrow)
    }

    public class CaseLabel
    {
        public Expr Low;
        public Expr High; // null = single label, otherwise Low..High
    }

    public class CaseBranch
    {
        public List<CaseLabel> Labels = new List<CaseLabel>();
        public Stmt Body;
    }

    public class WithStmt : Stmt
    {
        public List<Expr> Targets = new List<Expr>();
        public Stmt Body;
    }

    public class CaseStmt : Stmt
    {
        public Expr Selector;
        public List<CaseBranch> Branches = new List<CaseBranch>();
        public List<Stmt> ElseBody; // may be null
    }

    // ---- Expressions ----

    public abstract class Expr { }

    public class LiteralExpr : Expr
    {
        public string Text = ""; // number text, string value, true/false/null
        public bool IsString;
    }

    public class IdentExpr : Expr
    {
        public string Name = "";
    }

    public class MemberExpr : Expr
    {
        public Expr Target;
        public string Name = "";
    }

    public class CallExpr : Expr
    {
        public Expr Callee;
        public List<Expr> Args = new List<Expr>();
    }

    public class IndexExpr : Expr
    {
        public Expr Target;
        public List<Expr> Args = new List<Expr>();
    }

    public class BinaryExpr : Expr
    {
        public string Op = "";
        public Expr Left;
        public Expr Right;
    }

    public class SetElement
    {
        public Expr Low;
        public Expr High; // null = single element, otherwise Low..High
    }

    // Set literal: [dMon, dWed..dFri], [] for the empty set.
    public class SetLiteralExpr : Expr
    {
        public List<SetElement> Elements = new List<SetElement>();
    }

    // Parenthesized element list: array constant (10, 20, 30).
    // Nested lists are ArrayLiteralExpr elements (multi-dim const).
    public class ArrayLiteralExpr : Expr
    {
        public List<Expr> Elements = new List<Expr>();
    }

    public class UnaryExpr : Expr
    {
        public string Op = "";
        public Expr Operand;
    }
}
