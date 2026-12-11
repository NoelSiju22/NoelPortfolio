document.addEventListener("DOMContentLoaded", function () {

    const typingText = document.getElementById("typing-text");

    const roles = [
        "Software Developer",
        "Web Developer",
        "Blockchain DApp Developer",
        "AI Enthusiast"
    ];

    let roleIndex = 0;
    let characterIndex = 0;
    let deleting = false;

    function typeEffect() {

        const currentRole = roles[roleIndex];

        if (!deleting) {

            typingText.textContent =
                currentRole.substring(0, characterIndex + 1);

            characterIndex++;

            if (characterIndex === currentRole.length) {

                deleting = true;

                setTimeout(typeEffect, 1800);

                return;
            }

        } else {

            typingText.textContent =
                currentRole.substring(0, characterIndex - 1);

            characterIndex--;

            if (characterIndex === 0) {

                deleting = false;

                roleIndex++;

                if (roleIndex === roles.length) {
                    roleIndex = 0;
                }

            }
        }

        const speed = deleting ? 45 : 90;

        setTimeout(typeEffect, speed);
    }

    typeEffect();

    // ========================================
    // SCROLL REVEAL ANIMATION
    // ========================================

    const revealElements =
        document.querySelectorAll(".scroll-reveal");

    const revealObserver = new IntersectionObserver(
        function (entries) {

            entries.forEach(function (entry) {

                if (entry.isIntersecting) {

                    entry.target.classList.add("visible");

                } else {

                    entry.target.classList.remove("visible");

                }

            });

        },
        {
            threshold: 0.15
        }
    );

    revealElements.forEach(function (element) {

        revealObserver.observe(element);

    });

    // ========================================
    // PRIVATE PORTFOLIO CHAT
    // ========================================

    const chatDialog = document.getElementById("portfolio-chat-dialog");

    if (!chatDialog) {
        return;
    }

    const openChatButton = document.getElementById("open-portfolio-chat");
    const closeChatButton = document.getElementById("close-portfolio-chat");
    const nameStep = document.getElementById("chat-name-step");
    const messageStep = document.getElementById("chat-message-step");
    const startForm = document.getElementById("chat-start-form");
    const sendForm = document.getElementById("chat-send-form");
    const nameInput = document.getElementById("chat-visitor-name");
    const messageInput = document.getElementById("chat-message-input");
    const messageList = document.getElementById("chat-message-list");
    const chatStatus = document.getElementById("chat-status");
    const antiforgeryInput = document.querySelector("#chat-antiforgery-form input[name='__RequestVerificationToken']");
    let pollTimer = null;

    function setChatStatus(message) {
        chatStatus.textContent = message || "";
    }

    function requestHeaders(isPost) {
        const headers = { "Accept": "application/json" };

        if (isPost) {
            headers["Content-Type"] = "application/json";
            headers["RequestVerificationToken"] = antiforgeryInput ? antiforgeryInput.value : "";
        }

        return headers;
    }

    async function getConversation(path) {
        const response = await fetch(path, {
            method: "GET",
            credentials: "same-origin",
            headers: requestHeaders(false)
        });

        if (response.status === 204 || response.status === 401) {
            return null;
        }

        if (!response.ok) {
            throw new Error("Unable to load this conversation.");
        }

        return await response.json();
    }

    function renderMessages(conversation) {
        messageList.replaceChildren();

        conversation.messages.forEach(function (message) {
            const item = document.createElement("article");
            item.className = "chat-message " + (message.sender === "owner" ? "from-owner" : "from-visitor");

            const body = document.createElement("p");
            body.textContent = message.body;

            const time = document.createElement("time");
            const date = new Date(message.createdAtUtc);
            time.dateTime = date.toISOString();
            time.textContent = date.toLocaleString();

            item.append(body, time);
            messageList.append(item);
        });

        messageList.scrollTop = messageList.scrollHeight;
    }

    async function refreshConversation() {
        try {
            const conversation = await getConversation("/api/chat/messages");

            if (!conversation) {
                messageStep.hidden = true;
                nameStep.hidden = false;
                window.clearInterval(pollTimer);
                return;
            }

            nameStep.hidden = true;
            messageStep.hidden = false;
            renderMessages(conversation);
        } catch (error) {
            setChatStatus(error.message);
        }
    }

    async function openChat() {
        if (typeof chatDialog.showModal === "function") {
            chatDialog.showModal();
        } else {
            chatDialog.setAttribute("open", "open");
        }

        setChatStatus("");

        try {
            const conversation = await getConversation("/api/chat/current");

            if (conversation) {
                nameStep.hidden = true;
                messageStep.hidden = false;
                renderMessages(conversation);
                window.clearInterval(pollTimer);
                pollTimer = window.setInterval(refreshConversation, 5000);
            } else {
                nameStep.hidden = false;
                messageStep.hidden = true;
                nameInput.focus();
            }
        } catch (error) {
            setChatStatus(error.message);
        }
    }

    openChatButton.addEventListener("click", openChat);

    closeChatButton.addEventListener("click", function () {
        chatDialog.close();
        window.clearInterval(pollTimer);
    });

    chatDialog.addEventListener("click", function (event) {
        if (event.target === chatDialog) {
            chatDialog.close();
            window.clearInterval(pollTimer);
        }
    });

    startForm.addEventListener("submit", async function (event) {
        event.preventDefault();
        setChatStatus("Starting your private conversation…");

        try {
            const response = await fetch("/api/chat/start", {
                method: "POST",
                credentials: "same-origin",
                headers: requestHeaders(true),
                body: JSON.stringify({ name: nameInput.value })
            });

            const result = await response.json();

            if (!response.ok) {
                throw new Error(result.error || "Unable to start the conversation.");
            }

            setChatStatus("");
            nameStep.hidden = true;
            messageStep.hidden = false;
            renderMessages(result);
            messageInput.focus();
            window.clearInterval(pollTimer);
            pollTimer = window.setInterval(refreshConversation, 5000);
        } catch (error) {
            setChatStatus(error.message);
        }
    });

    sendForm.addEventListener("submit", async function (event) {
        event.preventDefault();
        const body = messageInput.value.trim();

        if (!body) {
            return;
        }

        setChatStatus("Sending…");

        try {
            const response = await fetch("/api/chat/messages", {
                method: "POST",
                credentials: "same-origin",
                headers: requestHeaders(true),
                body: JSON.stringify({ body: body })
            });

            const result = response.status === 204 ? {} : await response.json();

            if (!response.ok) {
                throw new Error(result.error || "Unable to send the message.");
            }

            messageInput.value = "";
            setChatStatus("");
            await refreshConversation();
        } catch (error) {
            setChatStatus(error.message);
        }
    });
});
