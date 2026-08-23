// TEMPORARY - scratch surface for exercising SAB0001 / SABS0001 / IDE0007 / IDE0090.
// Delete once the analyzer has real code to run against.
#pragma warning disable CA1822, IDE0059, CS0219, CS8321

using System.Collections.Generic;
using System.IO;

namespace Sab39.Core;

public interface IWidget;

public class Widget : IWidget
{
    public int Size { get; set; }

    public Widget()
    {
    }

    public Widget(int size) => Size = size;

    public static Widget Create() => new(1);
}

public sealed class DerivedWidget : Widget;

#if TESTING_ANALYZER
public sealed class AnalyzerScratch
{
    // 14. IDE0090 expected - 'var' was never legal on a field, so IDE0090 still owns this.
    private readonly Widget field = new Widget();

    private static Widget GetWidget() => new();

    public void Cases()
    {
        // 1. SAB0001 expected.
        var a = new Widget();

        // 2. SAB0001 expected (constructor args preserved).
        var b = new Widget(3);

        // 3. SAB0001 expected; the fix must keep the object initializer AND add empty parens.
        var c = new Widget { Size = 2 };

        // 4. SAB0001 expected. IDE0007 must be SUPPRESSED here.
        Widget d = new Widget();

        // 5. Clean - this is the destination form.
        Widget e = new();

        // 6. Clean - 'var' is right for a cast, and no editorconfig knob could have said so.
        var f = (object)a;

        // 7. Clean - 'var' is right for a factory method too.
        var g = Widget.Create();

        // 8. IDE0007 expected and NOT suppressed - the control proving SABS0001 is narrow.
        Widget h = GetWidget();

        // 9. Clean - anonymous type, can't be written any other way.
        var i = new { Size = 1 };

        // 10. Clean - array creation is a different syntax node.
        var j = new[] { 1, 2 };

        // 11. Clean - skipped, multiple declarators.
        Widget k = new(), l = new();

        // 12. SAB0001 expected on a using declaration.
        using var m = new MemoryStream();

        // 13. SAB0001 expected; the fix must produce a minimally-qualified generic type name.
        var n = new Dictionary<string, int>();

        // 15. SAB0001 expected - declared type is exactly the created type.
        DerivedWidget o = new DerivedWidget();

        // 16. Clean - 'IWidget p = new()' can't instantiate an interface.
        IWidget p = new Widget();

        // 17. Clean - 'Widget q = new()' would build a Widget, not a DerivedWidget.
        Widget q = new DerivedWidget();

        // 18. Clean - 'int? r = new()' is null, but 'new int()' is zero.
        int? r = new int();

        // 19. SAB0001 expected - nullable annotation on a reference type is fine to keep.
        Widget? s = new Widget();
    }

    // 20. IDE0090 expected - a return statement is target-typed and never took 'var'.
    public Widget Returned() => new Widget();
}

public sealed class BracesScratch
{
    private readonly object gate = new();

    public void Cases(bool c, bool d, int value)
    {
        // 21. Clean - the whole construct is on one line.
        if (c) A();

        // 22. SAB0002 expected - same statement, wrapped.
        if (c)
            A();

        // 23. Clean - braced, and still one line.
        if (c) { A(); }

        // 24. Clean - braced and multi-line, the ordinary case.
        if (c)
        {
            A();
            B();
        }

        // 25. Clean - a whole chain on one line.
        if (c) A(); else B();

        // 26. SAB0002 expected - chain broken across lines. One diagnostic, on the 'A()'.
        if (c) A();
        else B();

        // 27. SAB0002 expected - single line, but braces on one arm force them on the other.
        if (c) { A(); } else B();

        // 28. SAB0002 expected - same corollary across an 'else if'.
        if (c)
        {
            A();
        }
        else if (d) B();

        // 29. Clean - every arm braced.
        if (c)
        {
            A();
        }
        else if (d)
        {
            B();
        }
        else
        {
            A();
        }

        // 30. SAB0002 expected.
        for (var i = 0; i < 3; i++)
            A();

        // 31. Clean.
        foreach (var item in new[] { 1, 2 }) A();

        // 32. SAB0002 expected.
        while (c)
            A();

        // 33. SAB0002 expected - the 'while (c);' tail counts towards the construct's span.
        do
            A();
        while (c);

        // 34. SAB0002 expected on the outer 'using' - stacking is not exempt. The resources are
        //     declared up front, in the one form SAB0001 leaves alone, to keep the two rules' counts
        //     independent of each other.
        MemoryStream first = new(), second = new();

        using (first)
        using (second)
        {
            A();
        }

        // 35. Clean.
        lock (this.gate) A();

        // 36. SAB0002 expected - body shares the closing paren's line, but the condition wrapped, so
        //     the construct as a whole isn't on one line.
        if (c
            && d) A();

        // 37. SAB0002 expected - the case where "join onto one line" is the better of the two fixes.
        if (value < 0)
            return;
    }

    private static void A()
    {
    }

    private static void B()
    {
    }
}
#endif
