// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// Chèn tham số vào câu đã dịch (giống string.Format): formatText('Đã chọn {0} item ({1} dòng)', 2, 5).
// Câu dịch đưa từ view sang JS bằng @Json.Serialize(L["Key"].Value) (xem Views/Bom/Index.cshtml).
window.formatText = function (template) {
    var args = Array.prototype.slice.call(arguments, 1);
    return String(template).replace(/\{(\d+)\}/g, function (m, i) { return i < args.length ? args[i] : m; });
};

// Loading toàn màn hình (chặn thao tác khi đang gửi tác vụ lâu, vd. nút Tính):
//   PageLoading.show('Đang tính báo giá...');  PageLoading.hide();
// Không truyền chữ → dùng data-loading-text của <body> (đã dịch, _Layout.cshtml).
// Tự ẩn khi quay lại trang bằng nút Back (trang lấy từ bfcache vẫn còn lớp loading cũ).
window.PageLoading = (function () {
    var el = null;
    function show(text) {
        if (!el) {
            el = document.createElement('div');
            el.className = 'page-loading';
            el.setAttribute('role', 'status');
            el.setAttribute('aria-live', 'polite');
            el.innerHTML = '<div class="page-loading-box"><div class="spinner-border text-primary" aria-hidden="true"></div>'
                + '<div class="page-loading-text"></div></div>';
            document.body.appendChild(el);
        }
        el.querySelector('.page-loading-text').textContent = text || document.body.dataset.loadingText || '...';
        el.classList.add('show');
        document.body.classList.add('page-loading-open');
    }
    function hide() {
        if (el) el.classList.remove('show');
        document.body.classList.remove('page-loading-open');
    }
    window.addEventListener('pageshow', function (e) { if (e.persisted) hide(); });
    return { show: show, hide: hide };
})();

// Ô nhập số (type="number"): đổi dấu phẩy thành dấu chấm khi gõ hoặc dán.
// Chrome bản tiếng Anh coi dấu phẩy là phân cách hàng nghìn ("17,2" → 172) mà không báo lỗi;
// ứng dụng quy ước số thập phân dùng dấu chấm.
(function () {
    function isNumberInput(el) {
        return el instanceof HTMLInputElement && el.type === 'number';
    }
    document.addEventListener('keydown', function (e) {
        if (e.key === ',' && isNumberInput(e.target) && document.execCommand('insertText', false, '.')) {
            e.preventDefault();
        }
    });
    document.addEventListener('paste', function (e) {
        var text = e.clipboardData ? e.clipboardData.getData('text') : '';
        if (text.indexOf(',') >= 0 && isNumberInput(e.target)
            && document.execCommand('insertText', false, text.trim().replace(/,/g, '.'))) {
            e.preventDefault();
        }
    });
})();
