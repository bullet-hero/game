namespace SimpleUITK
{
    /// <summary> Режимы активности экрана, если он управляется ViewManager </summary>
    public enum ViewManagedMode
    {
        /// <summary> Активен если находится в Stack и первым в очереди </summary>
        InStackFront = 0,
        /// <summary> Активен если находится в Stack </summary>
        InStack = 1, 
        /// <summary> Активен если находится в Registry </summary>
        Always = 2, 
    }
}