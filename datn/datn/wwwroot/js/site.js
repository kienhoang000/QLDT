// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
// Hàm Global: Chuẩn hóa chuỗi tiếng Việt (Bỏ dấu, đưa về in thường, xóa khoảng trắng thừa)
// Biến nó thành thuộc tính của đối tượng window để trang nào cũng gọi được
window.vnNormalize = function (str) {
    if (!str) return "";
    str = str.replace(/à|á|ạ|ả|ã|â|ầ|ấ|ậ|ẩ|ẫ|ă|ằ|ắ|ặ|ẳ|ẵ/g, "a");
    str = str.replace(/è|é|ẹ|ẻ|ẽ|ê|ề|ế|ệ|ể|ễ/g, "e");
    str = str.replace(/ì|í|ị|ỉ|ĩ/g, "i");
    str = str.replace(/ò|ó|ọ|ả|õ|ô|ồ|ố|ộ|ổ|ỗ|ơ|ờ|ớ|ợ|ở|ỡ/g, "o");
    str = str.replace(/ù|ú|ụ|ủ|ũ|ư|ừ|ứ|ự|ử|ữ/g, "u");
    str = str.replace(/ỳ|ý|ỵ|ỷ|ỹ/g, "y");
    str = str.replace(/đ/g, "d");
    str = str.replace(/À|Á|Ạ|Ả|Ã|Â|Ầ|Ấ|Ậ|Ẩ|Ẫ|Ă|Ằ|Ắ|Ặ|Ẳ|Ẵ/g, "A");
    str = str.replace(/È|É|Ẹ|Ẻ|Ẽ|Ê|Ề|Ế|Ệ|Ể|Ễ/g, "E");
    str = str.replace(/Ì|Í|Ị|Ỉ|Ĩ/g, "I");
    str = str.replace(/Ò|Ó|Ọ|Ỏ|Õ|Ô|Ồ|Ố|Ộ|Ổ|Ỗ|Ơ|Ờ|Ớ|Ợ|Ở|Ỡ/g, "O");
    str = str.replace(/Ù|Ú|Ụ|Ủ|Ũ|Ư|Ừ|Ứ|Ự|Ử|Ữ/g, "U");
    str = str.replace(/Ỳ|Ý|Y|Ỷ|Ỹ/g, "Y");
    str = str.replace(/Đ/g, "D");
    // Xử lý các dấu thanh điệu tách rời
    str = str.normalize("NFD").replace(/[\u0300-\u036f]/g, "");

    return str.toLowerCase().trim();
};
function toggleChat() {
    var box = document.getElementById('ai-chat-box');
    box.style.display = box.style.display === 'none' ? 'block' : 'none';
}

function handleEnter(e) {
    if (e.key === 'Enter') sendToAI();
}

function sendToAI() {
    var input = document.getElementById('chatInput');
    var msg = input.value.trim();
    if (!msg) return;

    var chatHistory = document.getElementById('chatHistory');

    // 1. In tin nhắn của người dùng lên màn hình (Căn phải)
    chatHistory.innerHTML += `
        <div class="d-flex justify-content-end mb-3">
            <div class="bg-primary text-white p-2 rounded shadow-sm" style="max-width: 80%; border-bottom-right-radius: 0;">
                <span class="small">${msg}</span>
            </div>
        </div>
    `;
    input.value = '';
    chatHistory.scrollTop = chatHistory.scrollHeight; // Cuộn xuống dưới cùng

    // 2. In khung "Đang gõ..."
    var typingId = "typing-" + Date.now();
    chatHistory.innerHTML += `
        <div class="d-flex mb-3" id="${typingId}">
            <div class="bg-white text-muted p-2 rounded shadow-sm fst-italic" style="max-width: 80%; border-bottom-left-radius: 0;">
                <span class="small"><i class="bi bi-three-dots"></i> AI đang suy nghĩ...</span>
            </div>
        </div>
    `;
    chatHistory.scrollTop = chatHistory.scrollHeight;

    // 3. Gửi AJAX lên Controller C#
    fetch('/AIChat/Ask', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify({ Message: msg })
    })
        .then(res => res.json())
        .then(data => {
            // Xóa khung "Đang gõ..."
            document.getElementById(typingId).remove();

            // 4. In kết quả AI trả về (Căn trái)
            if (data.success) {
                // Thay ký tự \n bằng <br> để xuống dòng HTML
                var formattedReply = data.reply.replace(/\n/g, '<br>');
                chatHistory.innerHTML += `
                <div class="d-flex mb-3">
                    <div class="bg-white p-2 rounded shadow-sm text-dark border border-primary border-opacity-25" style="max-width: 85%; border-bottom-left-radius: 0;">
                        <span class="small">${formattedReply}</span>
                    </div>
                </div>
            `;
            } else {
                chatHistory.innerHTML += `<div class="text-danger small text-center my-2">${data.message}</div>`;
            }
            chatHistory.scrollTop = chatHistory.scrollHeight;
        })
        .catch(err => {
            document.getElementById(typingId).remove();
            chatHistory.innerHTML += `<div class="text-danger small text-center my-2">Lỗi kết nối.</div>`;
        });
}