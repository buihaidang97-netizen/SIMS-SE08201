using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SIMS.Models;

/// <summary>
/// Đọc số thực từ form theo InvariantCulture: input type="number" luôn gửi dấu chấm ("7.5"),
/// còn culture vi-VN coi dấu chấm là phân cách hàng nghìn nên sẽ hiểu thành 75.
/// </summary>
public sealed class InvariantDoubleModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var raw = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue;
        var nullable = Nullable.GetUnderlyingType(bindingContext.ModelType) != null;

        if (string.IsNullOrWhiteSpace(raw))
        {
            if (nullable) bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, raw, raw);
        if (double.TryParse(raw.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value))
        {
            bindingContext.Result = ModelBindingResult.Success(value);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Giá trị phải là một số hợp lệ.");
        }
        return Task.CompletedTask;
    }
}
