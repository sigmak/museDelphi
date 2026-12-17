using System;
using System.Collections.Generic;

namespace MuseDelphi.Designer.Core
{
    /// <summary>How a property value is edited in the inspector.</summary>
    public enum PropertyKind
    {
        Text,       // quoted Delphi string literal
        Number,     // integer
        Bool,       // True / False
        Enum,       // one of Options (ident)
        Color,      // clXxx ident
        Set,        // [a, b] raw text
        StringList, // ('a' 'b') raw text
        Reference,  // component name, raw text
        Raw         // anything else, raw DFM text
    }

    public class PropertyInfo
    {
        public string Name = "";
        public string Category = "Other";
        public PropertyKind Kind = PropertyKind.Raw;
        /// <summary>Default value as raw DFM text.</summary>
        public string DefaultRaw = "";
        /// <summary>Choices for Enum kind; null otherwise.</summary>
        public string[] Options;
    }

    public class EventInfo
    {
        public string Name = "";
        /// <summary>Delphi parameter list, e.g. "(Sender: TObject)".</summary>
        public string Signature = "(Sender: TObject)";
    }

    /// <summary>
    /// Per-class property and event catalogs for the Object
    /// Inspector, modelled on the Delphi 7 Object Inspector.
    /// Properties carry category, editor kind, and the Delphi
    /// default value so the inspector can show the full list
    /// (defaults muted) instead of only what the DFM stores.
    ///
    /// Events list only what the museDelphi VCL wrappers
    /// (MuseDelphi.Vcl Vcl.cs / Grids.cs) actually implement;
    /// unsupported Delphi events are deliberately absent so the
    /// designer never offers wiring the runtime cannot run.
    /// </summary>
    public static class PropertyCatalog
    {
        public static readonly string[] CategoryOrder =
        {
            "Component", "Layout", "Appearance", "Behavior",
            "Data", "Other"
        };

        private static readonly string[] ColorOptions =
        {
            "clBtnFace", "clWindow", "clWhite", "clBlack",
            "clRed", "clGreen", "clBlue", "clYellow", "clGray",
            "clSilver", "clMaroon", "clNavy", "clTeal",
            "clMoneyGreen", "clSkyBlue", "clCream", "clNone",
            "clDefault"
        };

        private static PropertyInfo P(string name, string category,
            PropertyKind kind, string defaultRaw)
        {
            return new PropertyInfo
            {
                Name = name, Category = category, Kind = kind,
                DefaultRaw = defaultRaw
            };
        }

        private static PropertyInfo E(string name, string category,
            string defaultRaw, params string[] options)
        {
            return new PropertyInfo
            {
                Name = name, Category = category,
                Kind = PropertyKind.Enum, DefaultRaw = defaultRaw,
                Options = options
            };
        }

        private static PropertyInfo Bool(string name,
            string category, bool defaultValue)
        {
            return P(name, category, PropertyKind.Bool,
                defaultValue ? "True" : "False");
        }

        private static PropertyInfo Num(string name,
            string category, int defaultValue)
        {
            return P(name, category, PropertyKind.Number,
                defaultValue.ToString());
        }

        private static PropertyInfo Text(string name,
            string category, string defaultText)
        {
            return P(name, category, PropertyKind.Text,
                "'" + defaultText.Replace("'", "''") + "'");
        }

        private static void AddCommonVisual(List<PropertyInfo> list)
        {
            list.Add(Num("Left", "Layout", 0));
            list.Add(Num("Top", "Layout", 0));
            list.Add(Num("Width", "Layout", 0));
            list.Add(Num("Height", "Layout", 0));
            list.Add(E("Align", "Layout", "alNone",
                "alNone", "alTop", "alBottom", "alLeft",
                "alRight", "alClient", "alCustom"));
            list.Add(P("Anchors", "Layout", PropertyKind.Set,
                "[akLeft, akTop]"));
            list.Add(Num("TabOrder", "Layout", 0));
            list.Add(Bool("TabStop", "Layout", true));
            list.Add(P("Color", "Appearance", PropertyKind.Color,
                "clBtnFace"));
            list.Add(Text("Font.Name", "Appearance", "MS Sans Serif"));
            list.Add(Num("Font.Size", "Appearance", 8));
            list.Add(P("Font.Style", "Appearance",
                PropertyKind.Set, "[]"));
            list.Add(P("Font.Color", "Appearance",
                PropertyKind.Color, "clWindowText"));
            list.Add(Bool("ParentFont", "Appearance", true));
            list.Add(Bool("ParentColor", "Appearance", true));
            list.Add(Bool("Visible", "Appearance", true));
            list.Add(Bool("Enabled", "Behavior", true));
            list.Add(Text("Hint", "Behavior", ""));
            list.Add(Bool("ShowHint", "Behavior", false));
            list.Add(E("Cursor", "Behavior", "crDefault",
                "crDefault", "crArrow", "crCross", "crIBeam",
                "crSizeNS", "crSizeWE", "crSizeNWSE",
                "crSizeNESW", "crHandPoint", "crHourGlass",
                "crNo", "crHelp"));
            list.Add(P("PopupMenu", "Behavior",
                PropertyKind.Reference, ""));
            list.Add(Num("Tag", "Other", 0));
            list.Add(Bool("Locked", "Other", false));
        }

        private static void AddNonVisual(List<PropertyInfo> list)
        {
            list.Add(Num("Left", "Layout", 0));
            list.Add(Num("Top", "Layout", 0));
            list.Add(Num("Tag", "Other", 0));
            list.Add(Bool("Locked", "Other", false));
        }

        private static void AddCaption(List<PropertyInfo> list)
        {
            list.Add(Text("Caption", "Appearance", ""));
        }

        private static void AddText(List<PropertyInfo> list)
        {
            list.Add(Text("Text", "Appearance", ""));
        }

        /// <summary>
        /// Full property list for a component class. isRoot marks
        /// the DFM root (form/frame/data module, whose class name
        /// is user-defined, so the union of root properties is
        /// offered). Unknown classes get the common visual set.
        /// </summary>
        public static List<PropertyInfo> ForClass(string className,
            bool isRoot)
        {
            var list = new List<PropertyInfo>();
            if (isRoot)
            {
                AddCaption(list);
                list.Add(Num("Left", "Layout", 0));
                list.Add(Num("Top", "Layout", 0));
                list.Add(Num("Width", "Layout", 0));
                list.Add(Num("Height", "Layout", 0));
                list.Add(Num("ClientWidth", "Layout", 0));
                list.Add(Num("ClientHeight", "Layout", 0));
                list.Add(E("Position", "Layout", "poDesigned",
                    "poDesigned", "poDefault", "poDefaultPosOnly",
                    "poDefaultSizeOnly", "poScreenCenter",
                    "poDesktopCenter", "poMainFormCenter",
                    "poOwnerFormCenter"));
                list.Add(E("BorderStyle", "Appearance", "bsSizeable",
                    "bsNone", "bsSingle", "bsSizeable", "bsDialog",
                    "bsToolWindow", "bsSizeToolWin"));
                list.Add(E("WindowState", "Appearance", "wsNormal",
                    "wsNormal", "wsMinimized", "wsMaximized"));
                list.Add(P("Color", "Appearance",
                    PropertyKind.Color, "clBtnFace"));
                list.Add(Text("Font.Name", "Appearance",
                    "MS Sans Serif"));
                list.Add(Num("Font.Size", "Appearance", 8));
                list.Add(P("Font.Style", "Appearance",
                    PropertyKind.Set, "[]"));
                list.Add(P("Font.Color", "Appearance",
                    PropertyKind.Color, "clWindowText"));
                list.Add(Bool("KeyPreview", "Behavior", false));
                list.Add(P("Menu", "Behavior",
                    PropertyKind.Reference, ""));
                list.Add(Bool("Visible", "Appearance", true));
                list.Add(Num("Tag", "Other", 0));
                list.Add(Bool("Locked", "Other", false));
                return list;
            }

            switch (className)
            {
                case "TTimer":
                    AddNonVisual(list);
                    list.Add(Num("Interval", "Behavior", 1000));
                    list.Add(Bool("Enabled", "Behavior", true));
                    return list;
                case "TMainMenu":
                case "TPopupMenu":
                    AddNonVisual(list);
                    list.Add(Bool("AutoHotkeys", "Behavior", true));
                    return list;
                case "TMenuItem":
                    AddCaption(list);
                    list.Add(Bool("Checked", "Behavior", false));
                    list.Add(Bool("Enabled", "Behavior", true));
                    list.Add(Bool("Visible", "Appearance", true));
                    list.Add(Text("ShortCut", "Behavior", ""));
                    list.Add(Num("Tag", "Other", 0));
                    list.Add(Bool("Locked", "Other", false));
                    return list;
                case "TOpenDialog":
                case "TSaveDialog":
                    AddNonVisual(list);
                    list.Add(Text("Title", "Appearance", ""));
                    list.Add(Text("Filter", "Data", ""));
                    list.Add(Text("FileName", "Data", ""));
                    list.Add(Text("InitialDir", "Data", ""));
                    list.Add(Text("DefaultExt", "Data", ""));
                    list.Add(Num("FilterIndex", "Data", 1));
                    list.Add(P("Options", "Behavior",
                        PropertyKind.Set, "[]"));
                    return list;
            }

            AddCommonVisual(list);
            switch (className)
            {
                case "TButton":
                    AddCaption(list);
                    list.Add(Bool("Default", "Behavior", false));
                    list.Add(Bool("Cancel", "Behavior", false));
                    list.Add(E("ModalResult", "Behavior", "mrNone",
                        "mrNone", "mrOk", "mrCancel", "mrAbort",
                        "mrRetry", "mrIgnore", "mrYes", "mrNo"));
                    break;
                case "TEdit":
                    AddText(list);
                    list.Add(Bool("ReadOnly", "Behavior", false));
                    list.Add(Num("MaxLength", "Behavior", 0));
                    list.Add(Text("PasswordChar", "Behavior", ""));
                    list.Add(E("CharCase", "Behavior", "ecNormal",
                        "ecNormal", "ecUpperCase", "ecLowerCase"));
                    list.Add(E("Alignment", "Appearance",
                        "taLeftJustify", "taLeftJustify",
                        "taRightJustify", "taCenter"));
                    break;
                case "TLabel":
                case "TStaticText":
                    AddCaption(list);
                    list.Add(Bool("AutoSize", "Layout", true));
                    list.Add(Bool("WordWrap", "Appearance", false));
                    list.Add(Bool("Transparent", "Appearance",
                        false));
                    list.Add(E("Alignment", "Appearance",
                        "taLeftJustify", "taLeftJustify",
                        "taRightJustify", "taCenter"));
                    break;
                case "TMemo":
                    list.Add(P("Lines.Strings", "Data",
                        PropertyKind.StringList, "()"));
                    list.Add(Bool("ReadOnly", "Behavior", false));
                    list.Add(Bool("WordWrap", "Appearance", true));
                    list.Add(Num("MaxLength", "Behavior", 0));
                    list.Add(E("ScrollBars", "Appearance",
                        "ssNone", "ssNone", "ssHorizontal",
                        "ssVertical", "ssBoth"));
                    list.Add(Bool("WantTabs", "Behavior", false));
                    list.Add(Bool("WantReturns", "Behavior", true));
                    break;
                case "TCheckBox":
                    AddCaption(list);
                    list.Add(Bool("Checked", "Behavior", false));
                    list.Add(Bool("AllowGrayed", "Behavior", false));
                    list.Add(E("State", "Behavior", "cbUnchecked",
                        "cbUnchecked", "cbChecked", "cbGrayed"));
                    break;
                case "TRadioButton":
                    AddCaption(list);
                    list.Add(Bool("Checked", "Behavior", false));
                    break;
                case "TPanel":
                    AddCaption(list);
                    list.Add(E("BevelOuter", "Appearance",
                        "bvRaised", "bvNone", "bvLowered",
                        "bvRaised", "bvSpace"));
                    list.Add(E("BevelInner", "Appearance", "bvNone",
                        "bvNone", "bvLowered", "bvRaised",
                        "bvSpace"));
                    list.Add(E("Alignment", "Appearance",
                        "taCenter", "taLeftJustify",
                        "taRightJustify", "taCenter"));
                    break;
                case "TGroupBox":
                    AddCaption(list);
                    break;
                case "TComboBox":
                    AddText(list);
                    list.Add(P("Items.Strings", "Data",
                        PropertyKind.StringList, "()"));
                    list.Add(Num("ItemIndex", "Data", -1));
                    list.Add(E("Style", "Appearance",
                        "csDropDown", "csDropDown",
                        "csSimple", "csDropDownList",
                        "csOwnerDrawFixed",
                        "csOwnerDrawVariable"));
                    list.Add(Num("DropDownCount", "Behavior", 8));
                    list.Add(Bool("Sorted", "Behavior", false));
                    list.Add(Num("MaxLength", "Behavior", 0));
                    break;
                case "TListBox":
                    list.Add(P("Items.Strings", "Data",
                        PropertyKind.StringList, "()"));
                    list.Add(Num("ItemIndex", "Data", -1));
                    list.Add(Bool("MultiSelect", "Behavior",
                        false));
                    list.Add(Bool("Sorted", "Behavior", false));
                    list.Add(Num("Columns", "Layout", 0));
                    list.Add(E("Style", "Appearance",
                        "lbStandard", "lbStandard",
                        "lbOwnerDrawFixed",
                        "lbOwnerDrawVariable",
                        "lbVirtual", "lbVirtualOwnerDraw"));
                    break;
                case "TImage":
                    list.Add(Bool("Stretch", "Appearance", false));
                    list.Add(Bool("Center", "Appearance", false));
                    list.Add(Bool("Proportional", "Appearance",
                        false));
                    list.Add(Bool("AutoSize", "Layout", false));
                    list.Add(Bool("Transparent", "Appearance",
                        false));
                    break;
                case "TShape":
                    list.Add(E("Shape", "Appearance", "stRectangle",
                        "stRectangle", "stSquare",
                        "stRoundRect", "stRoundSquare",
                        "stEllipse", "stCircle"));
                    list.Add(P("Brush.Color", "Appearance",
                        PropertyKind.Color, "clWhite"));
                    list.Add(P("Pen.Color", "Appearance",
                        PropertyKind.Color, "clBlack"));
                    list.Add(Num("Pen.Width", "Appearance", 1));
                    break;
                case "TBevel":
                    list.Add(E("Style", "Appearance", "bsLowered",
                        "bsLowered", "bsRaised"));
                    list.Add(E("Shape", "Appearance", "bsBox",
                        "bsBox", "bsFrame", "bsTopLine",
                        "bsBottomLine", "bsLeftLine",
                        "bsRightLine", "bsSpacer"));
                    break;
                case "TProgressBar":
                    list.Add(Num("Min", "Data", 0));
                    list.Add(Num("Max", "Data", 100));
                    list.Add(Num("Position", "Data", 0));
                    list.Add(Num("Step", "Behavior", 10));
                    list.Add(E("Orientation", "Layout",
                        "pbHorizontal", "pbHorizontal",
                        "pbVertical"));
                    break;
                case "TTrackBar":
                    list.Add(Num("Min", "Data", 0));
                    list.Add(Num("Max", "Data", 10));
                    list.Add(Num("Position", "Data", 0));
                    list.Add(Num("Frequency", "Behavior", 1));
                    list.Add(Num("PageSize", "Behavior", 2));
                    list.Add(E("Orientation", "Layout",
                        "trHorizontal", "trHorizontal",
                        "trVertical"));
                    break;
                case "TUpDown":
                    list.Add(Num("Min", "Data", 0));
                    list.Add(Num("Max", "Data", 100));
                    list.Add(Num("Position", "Data", 0));
                    list.Add(Num("Increment", "Behavior", 1));
                    list.Add(P("Associate", "Behavior",
                        PropertyKind.Reference, ""));
                    break;
                case "TDateTimePicker":
                    list.Add(E("Kind", "Behavior", "dtkDate",
                        "dtkDate", "dtkTime"));
                    list.Add(Text("Format", "Appearance", ""));
                    list.Add(Bool("ShowCheckbox", "Appearance",
                        false));
                    list.Add(Bool("Checked", "Behavior", true));
                    break;
                case "TPageControl":
                    list.Add(Num("ActivePageIndex", "Data", 0));
                    list.Add(P("ActivePage", "Data",
                        PropertyKind.Reference, ""));
                    list.Add(E("TabPosition", "Layout", "tpTop",
                        "tpTop", "tpBottom", "tpLeft", "tpRight"));
                    list.Add(Bool("MultiLine", "Layout", false));
                    break;
                case "TTabSheet":
                    AddCaption(list);
                    list.Add(Bool("TabVisible", "Appearance",
                        true));
                    list.Add(P("PageControl", "Data",
                        PropertyKind.Reference, ""));
                    break;
                case "TStringGrid":
                case "TDrawGrid":
                    list.Add(Num("ColCount", "Data", 5));
                    list.Add(Num("RowCount", "Data", 5));
                    list.Add(Num("FixedCols", "Data", 1));
                    list.Add(Num("FixedRows", "Data", 1));
                    list.Add(Num("DefaultColWidth", "Layout", 64));
                    list.Add(Num("DefaultRowHeight", "Layout", 24));
                    list.Add(P("Options", "Behavior",
                        PropertyKind.Set,
                        "[goFixedVertLine, goFixedHorzLine, " +
                        "goVertLine, goHorzLine, goRangeSelect]"));
                    break;
                case "TDBGrid":
                    list.Add(P("DataSource", "Data",
                        PropertyKind.Reference, ""));
                    list.Add(P("Options", "Behavior",
                        PropertyKind.Set,
                        "[dgTitles, dgIndicator, dgColumnResize, " +
                        "dgColLines, dgRowLines, dgTabs, " +
                        "dgConfirmDelete, dgCancelOnExit]"));
                    list.Add(Bool("ReadOnly", "Behavior", false));
                    break;
                case "TDBEdit":
                    list.Add(P("DataSource", "Data",
                        PropertyKind.Reference, ""));
                    list.Add(Text("DataField", "Data", ""));
                    list.Add(Bool("ReadOnly", "Behavior", false));
                    list.Add(Num("MaxLength", "Behavior", 0));
                    break;
                case "TDBText":
                    AddCaption(list);
                    list.Add(P("DataSource", "Data",
                        PropertyKind.Reference, ""));
                    list.Add(Text("DataField", "Data", ""));
                    break;
                case "TDBNavigator":
                    list.Add(P("DataSource", "Data",
                        PropertyKind.Reference, ""));
                    list.Add(P("VisibleButtons", "Appearance",
                        PropertyKind.Set,
                        "[nbFirst, nbPrior, nbNext, nbLast, " +
                        "nbInsert, nbDelete, nbEdit, nbPost, " +
                        "nbCancel, nbRefresh]"));
                    list.Add(Bool("ConfirmDelete", "Behavior",
                        true));
                    list.Add(Bool("Flat", "Appearance", false));
                    break;
                case "TTreeView":
                    list.Add(Bool("ReadOnly", "Behavior", false));
                    list.Add(Bool("ShowLines", "Appearance", true));
                    list.Add(Bool("ShowRoot", "Appearance", true));
                    list.Add(Bool("ShowButtons", "Appearance",
                        true));
                    list.Add(Bool("HideSelection", "Appearance",
                        true));
                    list.Add(Num("Indent", "Layout", 19));
                    list.Add(E("SortType", "Behavior", "stNone",
                        "stNone", "stData", "stText", "stBoth"));
                    break;
                case "TListView":
                    list.Add(E("ViewStyle", "Appearance",
                        "vsIcon", "vsIcon", "vsSmallIcon",
                        "vsList", "vsReport"));
                    list.Add(Bool("ReadOnly", "Behavior", false));
                    list.Add(Bool("MultiSelect", "Behavior",
                        false));
                    list.Add(Bool("GridLines", "Appearance",
                        false));
                    list.Add(Bool("RowSelect", "Behavior", false));
                    list.Add(Bool("HideSelection", "Appearance",
                        true));
                    list.Add(E("SortType", "Behavior", "stNone",
                        "stNone", "stData", "stText", "stBoth"));
                    break;
            }
            return list;
        }

        /// <summary>Common properties of several classes (multi-select).</summary>
        public static List<PropertyInfo> CommonForClasses(
            List<string> classNames)
        {
            if (classNames == null || classNames.Count == 0)
                return new List<PropertyInfo>();
            List<PropertyInfo> result = ForClass(classNames[0],
                false);
            for (int i = 1; i < classNames.Count; i++)
            {
                var names = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);
                foreach (PropertyInfo info in ForClass(
                             classNames[i], false))
                    names.Add(info.Name);
                result.RemoveAll(delegate(PropertyInfo info)
                {
                    return !names.Contains(info.Name);
                });
            }
            return result;
        }

        public static string[] ColorChoices
        {
            get { return ColorOptions; }
        }

        private static EventInfo Ev(string name)
        {
            return new EventInfo { Name = name };
        }

        private static EventInfo Ev(string name, string signature)
        {
            return new EventInfo
            {
                Name = name, Signature = signature
            };
        }

        /// <summary>
        /// Events the museDelphi VCL wrapper for this class
        /// actually implements (checked against Vcl.cs/Grids.cs).
        /// Classes with no implemented events return an empty
        /// list; the inspector then shows only DFM-stored events.
        /// </summary>
        public static List<EventInfo> EventsForClass(
            string className, bool isRoot)
        {
            var list = new List<EventInfo>();
            if (isRoot)
            {
                // Form / frame / data-module union (root class
                // name is user-defined).
                list.Add(Ev("OnCreate"));
                list.Add(Ev("OnDestroy"));
                list.Add(Ev("OnClick"));
                return list;
            }
            switch (className)
            {
                case "TButton":
                case "TLabel":
                case "TCheckBox":
                case "TPanel":
                case "TGroupBox":
                case "TRadioButton":
                case "TShape":
                case "TStaticText":
                case "TMenuItem":
                case "TDBGrid":
                case "TDBNavigator":
                    list.Add(Ev("OnClick"));
                    break;
                case "TEdit":
                case "TMemo":
                case "TTrackBar":
                case "TPageControl":
                case "TDBEdit":
                    list.Add(Ev("OnChange"));
                    break;
                case "TComboBox":
                case "TListView":
                    list.Add(Ev("OnChange"));
                    list.Add(Ev("OnClick"));
                    list.Add(Ev("OnDblClick"));
                    break;
                case "TListBox":
                case "TImage":
                    list.Add(Ev("OnClick"));
                    list.Add(Ev("OnDblClick"));
                    break;
                case "TUpDown":
                case "TDateTimePicker":
                    list.Add(Ev("OnChange"));
                    list.Add(Ev("OnClick"));
                    break;
                case "TTabSheet":
                    list.Add(Ev("OnShow"));
                    list.Add(Ev("OnHide"));
                    break;
                case "TTimer":
                    list.Add(Ev("OnTimer"));
                    break;
                case "TStringGrid":
                case "TDrawGrid":
                    list.Add(Ev("OnClick"));
                    list.Add(Ev("OnSelectCell",
                        "(Sender: TObject; ACol, ARow: Integer; " +
                        "var CanSelect: Boolean)"));
                    break;
                case "TTreeView":
                    list.Add(Ev("OnChange",
                        "(Sender: TObject; Node: TTreeNode)"));
                    list.Add(Ev("OnClick"));
                    break;
                default:
                    // TBevel, TProgressBar, TMainMenu,
                    // TPopupMenu, dialogs, TDBText: the wrapper
                    // implements no events yet.
                    break;
            }
            return list;
        }
    }
}
