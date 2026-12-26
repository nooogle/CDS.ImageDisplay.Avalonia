using Avalonia.Input;
using Point = Avalonia.Point;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// One drag with a <see cref="SelectionTool"/>, from the press until it ends or is cancelled.
/// </summary>
/// <param name="start">Where the button was pressed, on the panel.</param>
/// <param name="cursor">The cursor to show throughout.</param>
internal abstract class SelectionDrag(Point start, StandardCursorType cursor)
{
    /// <summary>Where the button was pressed, on the panel.</summary>
    public Point Start { get; } = start;

    /// <summary>The cursor to show throughout.</summary>
    public StandardCursorType Cursor { get; } = cursor;

    /// <summary>
    /// Whether the selection follows the pointer. Until then it may only be a click. A tool can set this when
    /// it creates the drag, for a press that changes the selection at once.
    /// </summary>
    public bool IsMoving { get; set; }

    /// <summary>Moves the selection to follow the pointer.</summary>
    /// <param name="imagePosition">Where the pointer is on the image, or beside it.</param>
    /// <returns>Whether that changed it.</returns>
    public abstract bool Follow(PointF imagePosition);

    /// <summary>Goes back to the selection from before the drag.</summary>
    /// <returns>Whether that changed it.</returns>
    public abstract bool Revert();

    /// <summary>Changes the selection as a click does.</summary>
    public abstract void Click();

    /// <summary>Raises the tool's event for a selection being dragged.</summary>
    public abstract void Report();

    /// <summary>Makes the result the tool's selection, if it differs from the one before the drag.</summary>
    public abstract void Commit();
}


/// <summary>
/// A drag of a selection of a particular type.
/// </summary>
/// <param name="start">Where the button was pressed, on the panel.</param>
/// <param name="cursor">The cursor to show throughout.</param>
/// <param name="original">The selection before the drag.</param>
/// <param name="clicked">The selection after a click, if that is all it is.</param>
/// <param name="follow">Gives the selection for a position of the pointer on the image.</param>
/// <param name="report">Raises the tool's event for a selection being dragged.</param>
/// <param name="commit">Makes a selection the tool's own and raises its event for a change by the user.</param>
internal sealed class SelectionDrag<T>(
    Point start,
    StandardCursorType cursor,
    T original,
    T clicked,
    Func<PointF, T> follow,
    Action<T> report,
    Action<T> commit) : SelectionDrag(start, cursor)
{
    private readonly T _original = original;

    /// <summary>The selection as it would be if the drag ended now.</summary>
    public T Current { get; private set; } = original;

    /// <inheritdoc/>
    public override bool Follow(PointF imagePosition) => Change(follow(imagePosition));

    /// <inheritdoc/>
    public override bool Revert() => Change(_original);

    /// <inheritdoc/>
    public override void Click() => Current = clicked;

    /// <inheritdoc/>
    public override void Report() => report(Current);

    /// <inheritdoc/>
    public override void Commit()
    {
        if (!AreEqual(Current, _original)) { commit(Current); }
    }

    private bool Change(T selection)
    {
        if (AreEqual(Current, selection)) { return false; }

        Current = selection;
        return true;
    }

    private static bool AreEqual(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);
}
