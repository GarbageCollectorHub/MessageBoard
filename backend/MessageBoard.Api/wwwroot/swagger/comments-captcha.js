


/*
     * Встраивает CAPTCHA в форму POST /api/comments в Swagger UI.
     * При открытии формы через Try it out запрашивает CAPTCHA, показывает картинку
     * и заполняет CaptchaId. Пользователь вводит код в CaptchaText.
     * Кнопка New CAPTCHA запрашивает новую картинку и очищает предыдущий ответ.
 */

(() => {
    function setField(input, value) {
        // Событие input обновляет значение, которое Swagger отправит в запросе.
        const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set;
        setter.call(input, value);
        input.dispatchEvent(new Event("input", { bubbles: true }));
    }

    function addCaptcha() {
        const operation = document.querySelector('.opblock-post [data-path="/api/comments"]')
            ?.closest(".opblock");
        const idInput = operation?.querySelector('tr[data-property-name="CaptchaId" i] input');
        const textCell = operation?.querySelector('tr[data-property-name="CaptchaText" i] .parameters-col_description');
        const textInput = textCell?.querySelector("input");

        if (!idInput || !textInput || textCell.querySelector(".comment-captcha")) {
            return;
        }

        const panel = document.createElement("div");
        panel.className = "comment-captcha";
        panel.style.marginBottom = "8px";

        const image = document.createElement("img");
        image.alt = "CAPTCHA";
        image.hidden = true;
        image.style.maxWidth = "100%";
        image.style.verticalAlign = "middle";
        image.style.marginRight = "8px";

        const refresh = document.createElement("button");
        refresh.type = "button";
        refresh.className = "btn";
        refresh.textContent = "New CAPTCHA";

        const status = document.createElement("span");
        status.setAttribute("role", "status");
        status.style.marginLeft = "8px";

        panel.append(image, refresh, status);
        textCell.prepend(panel);

        // Swagger подставляет 0 в числовое поле ParentId.
        // Для комментария верхнего уровня оставляем поле пустым.
        const parentIdInput = operation.querySelector('tr[data-property-name="ParentId" i] input');

        if (parentIdInput?.value === "0") {
            setField(parentIdInput, "");
        }

        async function loadCaptcha() {
            refresh.disabled = true;
            status.textContent = "Loading CAPTCHA…";

            try {
                const response = await fetch("/api/captcha", { method: "POST" });

                if (response.status === 429) {
                    const seconds = response.headers.get("Retry-After");

                    status.textContent = seconds
                        ? `Too many requests. Try again in ${seconds} seconds.`
                        : "Too many requests. Please try again later.";

                    return;
                }

                if (!response.ok) {
                    throw new Error(`CAPTCHA request failed with status ${response.status}.`);
                }

                const { captchaId, imageDataUrl } = await response.json();

                // Пока выполнялся запрос, пользователь мог закрыть форму.
                if (panel.isConnected) {
                    // Заменяем CAPTCHA и очищаем введённый код только после успешного обновления.
                    setField(idInput, captchaId);
                    setField(textInput, "");

                    image.src = imageDataUrl;
                    image.hidden = false;
                    status.textContent = "";
                }
            } catch {
                status.textContent = "Could not load CAPTCHA. Try again.";
            } finally {
                refresh.disabled = false;
            }
        }

        refresh.addEventListener("click", loadCaptcha);
        void loadCaptcha();
    }

    // Swagger добавляет поля запроса на страницу после нажатия Try it out.
    document.addEventListener("DOMContentLoaded", () => {
        const swagger = document.getElementById("swagger-ui");
        new MutationObserver(addCaptcha).observe(swagger, { childList: true, subtree: true });
        addCaptcha();
    });
})();