// Vẽ biểu đồ trang Thống kê từ JSON do server render (id="report-charts").
(function () {
    const source = document.getElementById('report-charts');
    if (!source || !window.Chart) return;
    const charts = JSON.parse(source.textContent);
    const palette = ['#10b981', '#0ea5e9', '#f59e0b', '#f43f5e', '#8b5cf6', '#64748b'];

    document.querySelectorAll('[data-report-chart]').forEach(canvas => {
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
                    backgroundColor: doughnut ? palette : '#10b981',
                    borderRadius: doughnut ? 0 : 6
                }]
            },
            options: {
                maintainAspectRatio: false,
                plugins: { legend: { display: doughnut, position: 'bottom' } },
                scales: doughnut ? {} : { y: { beginAtZero: true } }
            }
        });
    });
})();
