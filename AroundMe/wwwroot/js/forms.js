document.querySelectorAll("[data-toggle-password]").forEach(button => {
    const input = document.getElementById(button.dataset.togglePassword);
    button.hidden = false;
    button.addEventListener("click", () => {
        input.type = input.type === "password" ? "text" : "password";
        button.textContent = input.type === "password" ? "Show" : "Hide";
    });
});
const rules = document.querySelectorAll("#rules li");
if (rules.length) {
    const password = document.getElementById("Password");
    const check = () => {
        const value = password.value;
        const valid = [value.length >= 8 && value.length <= 128, /[A-Z]/.test(value),
            /[a-z]/.test(value), /[0-9]/.test(value), /[\x21-\x2f\x3a-\x40\x5b-\x60\x7b-\x7e]/.test(value)];
        rules.forEach((rule, index) => rule.classList.toggle("met", valid[index]));
    };
    password.addEventListener("input", check);
    check();
}
const upload = document.getElementById("Photo");
if (upload) {
    const preview = document.getElementById("photo-preview");
    upload.addEventListener("change", () => {
        const file = upload.files[0];
        if (preview.src) URL.revokeObjectURL(preview.src);
        const large = file && file.size > 5242880;
        upload.setCustomValidity(large ? "Choose a photo under 5 MB." : "");
        preview.hidden = !file || large;
        if (!preview.hidden) preview.src = URL.createObjectURL(file);
        if (large) upload.reportValidity();
    });
}
