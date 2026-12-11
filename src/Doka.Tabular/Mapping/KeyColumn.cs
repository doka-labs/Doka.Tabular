namespace Doka.Tabular;

/// <summary>The key values of one key part for the rows of a table, kept typed for comparison.</summary>
internal abstract class KeyColumn
{
    /// <summary>Reads the value of a record; <see langword="false" /> when it is empty.</summary>
    public abstract bool Stage(
        object item
    );

    /// <summary>Keeps the staged value as the value of the next row.</summary>
    public abstract void Commit();

    public abstract bool Equal(
        int left,
        int right
    );

    public abstract int Hash(
        int row
    );
}
