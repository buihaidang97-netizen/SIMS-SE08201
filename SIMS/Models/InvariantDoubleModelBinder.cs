using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SIMS.Models;

// ============================================================================
// [CUSTOM MODEL BINDER CHO SỐ THỰC]  - gắn bằng [ModelBinder(typeof(InvariantDoubleModelBinder))]
// trên AssignmentFormViewModel.MaxScore và GradeFormViewModel.Score.
// VẤN ĐỀ: <input type="number"> gửi "7.5"; nhưng culture vi-VN hiểu "." là dấu phân cách hàng nghìn -> thành 75 (SAI).
// GIẢI PHÁP: tự đọc chuỗi, đổi "," thành "." rồi parse theo InvariantCulture -> 7.5 đúng.
// ============================================================================

/// <summary>
/// Đọc số thực từ form theo InvariantCulture: input type="number" luôn gửi dấu chấm ("7.5"),
/// còn culture vi-VN coi dấu chấm là phân cách hàng nghìn nên sẽ hiểu thành 75.
/// </summary>
public sealed class InvariantDoubleModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        // Lấy chuỗi gốc người dùng nhập.
        var raw = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue;
        // Thuộc tính có kiểu double? (cho phép null) hay không.
        var nullable = Nullable.GetUnderlyingType(bindingContext.ModelType) != null;

        // Ô để trống: double? -> null; double -> để mặc định.
        if (string.IsNullOrWhiteSpace(raw))
        {
            if (nullable) bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, raw, raw);
        // Chấp nhận cả "7,5" lẫn "7.5"; chặn Infinity/NaN.
        if (double.TryParse(raw.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value))
        {
            bindingContext.Result = ModelBindingResult.Success(value);
        }
        else
        {
            // Không phải số -> thêm lỗi vào ModelState (ModelState.IsValid = false).
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Giá trị phải là một số hợp lệ.");
        }
        return Task.CompletedTask;
    }
}
