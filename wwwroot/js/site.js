// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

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
