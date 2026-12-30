private bool _pollerReflectionInitialized;
private FieldInfo _pollerInstanceField;
private FieldInfo _rightPrimaryField;
private FieldInfo _rightSecondaryField;
private FieldInfo _leftPrimaryField;
private FieldInfo _leftSecondaryField;
private FieldInfo _rightTriggerFloatField;
private FieldInfo _leftTriggerFloatField;
private FieldInfo _rightGripFloatField;
private FieldInfo _leftGripFloatField;

private void EnsurePollerReflection()
{
    if (_pollerReflectionInitialized)
        return;

    _pollerReflectionInitialized = true;

    try
    {
        Type pollerType = FindTypeAcrossAssemblies("ControllerInputPoller");
        if (pollerType == null)
        {
            _logger?.LogWarning("[INPUT] ControllerInputPoller não encontrado.");
            return;
        }

        _pollerInstanceField = pollerType.GetField("instance", BindingFlags.Public | BindingFlags.Static);
        _rightPrimaryField = pollerType.GetField("rightControllerPrimaryButton", BindingFlags.Public | BindingFlags.Instance);
        _rightSecondaryField = pollerType.GetField("rightControllerSecondaryButton", BindingFlags.Public | BindingFlags.Instance);
        _leftPrimaryField = pollerType.GetField("leftControllerPrimaryButton", BindingFlags.Public | BindingFlags.Instance);
        _leftSecondaryField = pollerType.GetField("leftControllerSecondaryButton", BindingFlags.Public | BindingFlags.Instance);
        _rightTriggerFloatField = pollerType.GetField("rightControllerIndexFloat", BindingFlags.Public | BindingFlags.Instance);
        _leftTriggerFloatField = pollerType.GetField("leftControllerIndexFloat", BindingFlags.Public | BindingFlags.Instance);
        _rightGripFloatField = pollerType.GetField("rightControllerGripFloat", BindingFlags.Public | BindingFlags.Instance);
        _leftGripFloatField = pollerType.GetField("leftControllerGripFloat", BindingFlags.Public | BindingFlags.Instance);

        _logger?.LogInfo("[INPUT] ControllerInputPoller vinculado com sucesso.");
    }
    catch (Exception ex)
    {
        _logger?.LogDebug($"ControllerInputPoller reflection error: {ex.Message}");
    }
}

private object GetPollerInstance()
{
    EnsurePollerReflection();
    try
    {
        return _pollerInstanceField?.GetValue(null);
    }
    catch
    {
        return null;
    }
}

private bool GetPollerBool(FieldInfo field)
{
    object instance = GetPollerInstance();
    if (instance == null || field == null)
        return false;

    object val = field.GetValue(instance);
    return val is bool b && b;
}

private bool GetPollerFloatPressed(FieldInfo field, float threshold = 0.5f)
{
    object instance = GetPollerInstance();
    if (instance == null || field == null)
        return false;

    object val = field.GetValue(instance);
    return val is float f && f >= threshold;
}
