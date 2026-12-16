#!/usr/bin/env python3
"""Generate Unit1.dfm as a binary (TPF0) Delphi form file.

Same form as examples/01-Calculator/Unit1.dfm (text), written in the
Delphi component streaming format so the binary DFM parser can be
exercised end to end. The generated .dfm is not committed; run this
script first (see README.md).
"""
import os
import struct

VA_INT8, VA_INT16, VA_STRING, VA_IDENT, VA_SET = 2, 3, 6, 7, 11


def short(text):
    raw = text.encode("ascii")
    return bytes([len(raw)]) + raw


def prop_int(name, value):
    if -128 <= value <= 127:
        return short(name) + bytes([VA_INT8]) + struct.pack("<b", value)
    return short(name) + bytes([VA_INT16]) + struct.pack("<h", value)


def prop_string(name, value):
    return short(name) + bytes([VA_STRING]) + short(value)


def prop_ident(name, value):
    return short(name) + bytes([VA_IDENT]) + short(value)


def component(class_name, name, props, children=b""):
    return (short(class_name) + short(name) + b"".join(props)
            + b"\x00" + children + b"\x00")


def main():
    edit1 = component("TEdit", "Edit1", [
        prop_int("Left", 16), prop_int("Top", 16),
        prop_int("Width", 120), prop_int("Height", 21),
        prop_string("Text", "0"),
    ])
    edit2 = component("TEdit", "Edit2", [
        prop_int("Left", 152), prop_int("Top", 16),
        prop_int("Width", 120), prop_int("Height", 21),
        prop_string("Text", "0"),
    ])
    button = component("TButton", "Button1", [
        prop_int("Left", 16), prop_int("Top", 56),
        prop_int("Width", 75), prop_int("Height", 25),
        prop_string("Caption", "Add"),
        prop_ident("OnClick", "Button1Click"),
    ])
    label = component("TLabel", "Label1", [
        prop_int("Left", 112), prop_int("Top", 60),
        prop_int("Width", 65), prop_int("Height", 17),
        prop_string("Caption", "0"),
        # Set value: elements as short strings, empty string ends it.
        short("Font.Style") + bytes([VA_SET]) + short("fsBold") + b"\x00",
    ])
    form = component("TForm1", "Form1", [
        prop_int("Left", 200), prop_int("Top", 150),
        prop_int("Width", 320), prop_int("Height", 200),
        prop_string("Caption", "Calculator"),
        prop_ident("Color", "clBtnFace"),
    ], children=edit1 + edit2 + button + label)

    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Unit1.dfm")
    with open(path, "wb") as f:
        f.write(b"TPF0" + form)
    print("wrote", path)


if __name__ == "__main__":
    main()
