using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace SIMS.Tests.Helpers.Hieu;

/// <summary>Tiện ích cho unit test Controller/ViewModel của Hiếu.</summary>
internal static class HieuControllerTestHelper
{
    /// <summary>Gắn HttpContext + TempData trong RAM để action ghi TempData không lỗi.</summary>
    public static T WithTempData<T>(this T controller) where T : Controller
    {
        var http = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new MemoryTempDataProvider());
        return controller;
    }

    /// <summary>Chạy DataAnnotations như model binding, trả về tên các thuộc tính lỗi.</summary>
    public static List<string> ValidationErrors(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.SelectMany(r => r.MemberNames).ToList();
    }

    private sealed class MemoryTempDataProvider : ITempDataProvider
    {
        private IDictionary<string, object> _data = new Dictionary<string, object>();
        public IDictionary<string, object> LoadTempData(HttpContext context) => _data;
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) => _data = values;
    }
}
