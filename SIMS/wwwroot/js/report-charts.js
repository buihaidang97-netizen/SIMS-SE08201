// Vẽ biểu đồ trang Thống kê từ JSON do server render (id="report-charts").
// =====================================================================================
// [JS BIỂU ĐỒ BÁO CÁO]  dùng ở Views/Report/Index.cshtml, thư viện Chart.js.
// Server (ReportService) tính sẵn dữ liệu biểu đồ -> view in ra <script type="application/json" id="report-charts">.
// JS đọc JSON đó và vẽ vào từng <canvas data-report-chart="chỉ số">.
// Loại biểu đồ: "bar" (cột) hoặc "doughnut" (hình tròn khuyết).
// =====================================================================================
(function () {
    const source = document.getElementById('report-charts');
    // Không có dữ liệu hoặc chưa nạp được Chart.js -> bỏ qua.
    if (!source || !window.Chart) return;
    // Đọc JSON (textContent, không dùng innerHTML -> an toàn, không chạy mã).
    const charts = JSON.parse(source.textContent);
    // Bảng màu cho biểu đồ tròn.
    const palette = ['#10b981', '#0ea5e9', '#f59e0b', '#f43f5e', '#8b5cf6', '#64748b'];

    document.querySelectorAll('[data-report-chart]').forEach(canvas => {
        // Lấy dữ liệu biểu đồ theo chỉ số ghi trên canvas; không có số liệu thì không vẽ.
        const chart = charts[Number(canvas.dataset.reportChart)];
        if (!chart || chart.values.length === 0) return;
        const doughnut = chart.type === 'doughnut';
        new Chart(canvas, {
            type: chart.type,
            data: {
                labels: chart.labels,
                datasets: [{
                    label: chart.title,
                    data: chart.values,
                    // Tròn: mỗi phần 1 màu; Cột: một màu xanh, bo góc 6px.
                    backgroundColor: doughnut ? palette : '#10b981',
                    borderRadius: doughnut ? 0 : 6
                }]
            },
            options: {
                maintainAspectRatio: false,
                // Chú thích chỉ hiện với biểu đồ tròn; trục Y biểu đồ cột bắt đầu từ 0.
                plugins: { legend: { display: doughnut, position: 'bottom' } },
                scales: doughnut ? {} : { y: { beginAtZero: true } }
            }
        });
    });
})();
