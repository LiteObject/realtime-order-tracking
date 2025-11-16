const ordersGrid = document.getElementById("ordersGrid");
const ordersLoading = document.getElementById("ordersLoading");
const ordersError = document.getElementById("ordersError");
const activityFeed = document.getElementById("activityFeed");
const connectionStatus = document.getElementById("connectionStatus");
const connectionStatusText = document.getElementById("connectionStatusText");
const createOrderForm = document.getElementById("createOrderForm");
const formFeedback = document.getElementById("formFeedback");
const toastContainer = document.getElementById("toast-container");
const clearNotificationsButton = document.getElementById("clearNotificationsButton");

const statsElements = {
    ["pending"]: document.getElementById("statPending"),
    ["processing"]: document.getElementById("statProcessing"),
    ["shipped"]: document.getElementById("statShipped"),
    ["delivered"]: document.getElementById("statDelivered")
};

const orders = new Map();
const activity = [];
const activityLimit = 40;
const recentHighlights = new Map();
let eventSource;
let reconnectTimer;

const relativeTimeFormat = new Intl.RelativeTimeFormat("en", { numeric: "auto" });

function formatRelativeTime(date) {
    const now = Date.now();
    const diffMs = date - now;
    const diffSeconds = Math.round(diffMs / 1000);
    const diffMinutes = Math.round(diffSeconds / 60);
    const diffHours = Math.round(diffMinutes / 60);

    if (Math.abs(diffSeconds) < 60) {
        return relativeTimeFormat.format(Math.round(diffSeconds), "second");
    }

    if (Math.abs(diffMinutes) < 60) {
        return relativeTimeFormat.format(Math.round(diffMinutes), "minute");
    }

    if (Math.abs(diffHours) < 24) {
        return relativeTimeFormat.format(Math.round(diffHours), "hour");
    }

    const diffDays = Math.round(diffHours / 24);
    return relativeTimeFormat.format(Math.round(diffDays), "day");
}

function setConnectionStatus(status, message) {
    connectionStatus.dataset.status = status;
    connectionStatusText.textContent = message;
}

async function loadOrders() {
    try {
        const response = await fetch("/api/orders");
        if (!response.ok) {
            throw new Error(`Failed to load orders: ${response.status}`);
        }

        const data = await response.json();
        orders.clear();
        data.forEach(order => orders.set(order.orderId, order));
        renderOrders();
        renderStats();
        ordersLoading.hidden = true;
        ordersGrid.hidden = false;
        ordersError.hidden = true;
    } catch (error) {
        console.error(error);
        ordersLoading.hidden = true;
        ordersError.hidden = false;
        setTimeout(loadOrders, 5000);
    }
}

function renderOrders() {
    const sorted = [...orders.values()].sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt));

    if (!sorted.length) {
        ordersGrid.innerHTML = "<div class=\"loading-state\">No orders yet. Waiting for new activity…</div>";
        return;
    }

    ordersGrid.innerHTML = sorted.map(order => {
        const statusClass = `badge-${order.status.toLowerCase()}`;
        const createdAt = new Date(order.createdAt);
        const updatedAt = new Date(order.updatedAt);
        const isRecent = recentHighlights.has(order.orderId);

        return `
            <article class="order-card" data-status="${order.status.toLowerCase()}" data-recent="${isRecent}" aria-live="polite">
                <div class="order-header">
                    <span class="order-id">#${order.orderId.slice(0, 8)}</span>
                    <span class="status-badge ${statusClass}">${order.status}</span>
                </div>
                <div class="order-meta">
                    <strong>${order.customerName}</strong>
                    <span>${order.product}</span>
                    <span data-time="${updatedAt.toISOString()}" data-label="Updated" class="order-updated">Updated ${formatRelativeTime(updatedAt)}</span>
                    <span data-time="${createdAt.toISOString()}" data-label="Created">Created ${formatRelativeTime(createdAt)}</span>
                </div>
            </article>`;
    }).join("");
}

function renderStats() {
    const counts = {
        pending: 0,
        processing: 0,
        shipped: 0,
        delivered: 0
    };

    for (const order of orders.values()) {
        const key = order.status.toLowerCase();
        counts[key] = (counts[key] ?? 0) + 1;
    }

    Object.entries(counts).forEach(([key, value]) => {
        const element = statsElements[key];
        if (element) {
            element.textContent = value;
        }
    });
}

function renderActivity() {
    if (!activity.length) {
        activityFeed.innerHTML = "<div class=\"loading-state\">No activity yet. Updates will appear here.</div>";
        return;
    }

    activityFeed.innerHTML = activity.map(entry => `
        <div class="activity-item" data-status="${entry.status.toLowerCase()}">
            <strong>${entry.title}</strong>
            <span>${entry.description}</span>
            <time datetime="${entry.timestamp.toISOString()}">${formatRelativeTime(entry.timestamp)}</time>
        </div>
    `).join("");
}

function pushActivity(order, message) {
    activity.unshift({
        title: `${order.customerName} · ${order.product}`,
        description: message,
        timestamp: new Date(order.updatedAt),
        status: order.status
    });

    if (activity.length > activityLimit) {
        activity.length = activityLimit;
    }

    renderActivity();
}

function createToast(title, body) {
    const toast = document.createElement("div");
    toast.className = "toast";
    toast.innerHTML = `<strong>${title}</strong><span>${body}</span>`;
    toastContainer.appendChild(toast);

    if (toastContainer.children.length > 5) {
        removeToast(toastContainer.firstElementChild);
    }

    updateNotificationControls();

    setTimeout(() => removeToast(toast), 5000);
}

function removeToast(toast) {
    if (!toast || toast.dataset.removing === "true") {
        return;
    }

    toast.dataset.removing = "true";
    let completed = false;

    const finalize = () => {
        if (completed) {
            return;
        }
        completed = true;
        toast.removeEventListener("transitionend", finalize);
        if (toast.isConnected) {
            toast.remove();
        }
        updateNotificationControls();
    };

    toast.addEventListener("transitionend", finalize);
    toast.classList.add("closing");
    setTimeout(finalize, 500);
}

function updateNotificationControls() {
    if (!clearNotificationsButton) {
        return;
    }

    const hasToasts = toastContainer.children.length > 0;
    clearNotificationsButton.disabled = !hasToasts;
}

function highlightOrder(orderId) {
    recentHighlights.set(orderId, Date.now());
    setTimeout(() => {
        recentHighlights.delete(orderId);
        renderOrders();
    }, 4000);
}

function handleOrderUpdate(order) {
    const existing = orders.get(order.orderId);

    if (existing) {
        const statusUnchanged = existing.status === order.status;
        const updatedSame = new Date(existing.updatedAt).getTime() === new Date(order.updatedAt).getTime();
        if (statusUnchanged && updatedSame) {
            return;
        }
    }

    orders.set(order.orderId, order);
    highlightOrder(order.orderId);
    renderOrders();
    renderStats();

    if (!existing) {
        pushActivity(order, "Order created and queued for processing.");
        createToast("New Order", `${order.customerName} placed an order for ${order.product}.`);
        return;
    }

    if (existing.status !== order.status) {
        pushActivity(order, `Status changed to ${order.status}.`);
        createToast("Status Update", `${order.product} for ${order.customerName} is now ${order.status}.`);
    } else {
        pushActivity(order, "Order details refreshed.");
    }
}

function updateRelativeTimeElements() {
    const elements = document.querySelectorAll("[data-time]");
    elements.forEach(element => {
        const date = new Date(element.getAttribute("data-time"));
        const label = element.getAttribute("data-label") ?? "Updated";
        element.textContent = `${label} ${formatRelativeTime(date)}`;
    });

    const activityTimes = activityFeed.querySelectorAll("time");
    activityTimes.forEach(timeElement => {
        const date = new Date(timeElement.getAttribute("datetime"));
        timeElement.textContent = formatRelativeTime(date);
    });
}

function connectEventSource() {
    if (eventSource) {
        eventSource.close();
    }

    setConnectionStatus("connecting", "Connecting…");

    eventSource = new EventSource("/api/orders/stream");

    eventSource.onopen = () => {
        clearTimeout(reconnectTimer);
        setConnectionStatus("connected", "Connected");
    };

    eventSource.onmessage = event => {
        try {
            const payload = JSON.parse(event.data);
            handleOrderUpdate(payload);
        } catch (error) {
            console.error("Failed to parse SSE payload", error);
        }
    };

    eventSource.onerror = () => {
        setConnectionStatus("disconnected", "Disconnected · retrying…");
        eventSource.close();
        scheduleReconnect();
    };
}

function scheduleReconnect() {
    if (reconnectTimer) {
        return;
    }

    reconnectTimer = setTimeout(() => {
        reconnectTimer = undefined;
        connectEventSource();
    }, 5000);
}

createOrderForm.addEventListener("submit", async event => {
    event.preventDefault();
    const formData = new FormData(createOrderForm);
    const payload = {
        customerName: formData.get("customerName")?.toString().trim() ?? "",
        product: formData.get("product")?.toString().trim() ?? ""
    };

    if (!payload.customerName || !payload.product) {
        formFeedback.textContent = "Please provide both customer name and product.";
        return;
    }

    try {
        createOrderForm.querySelector("button").disabled = true;
        formFeedback.textContent = "Creating order…";

        const response = await fetch("/api/orders", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(payload)
        });

        if (!response.ok) {
            const details = await response.text();
            throw new Error(details || `Failed with status ${response.status}`);
        }

        createOrderForm.reset();
        formFeedback.textContent = "Order created! Watch the activity feed for updates.";
    } catch (error) {
        console.error(error);
        formFeedback.textContent = "Unable to create order. Please try again.";
    } finally {
        createOrderForm.querySelector("button").disabled = false;
        setTimeout(() => { formFeedback.textContent = ""; }, 4000);
    }
});

clearNotificationsButton?.addEventListener("click", () => {
    [...toastContainer.children].forEach(toast => removeToast(toast));
});

window.addEventListener("beforeunload", () => {
    eventSource?.close();
    clearTimeout(reconnectTimer);
});

setInterval(updateRelativeTimeElements, 15000);

loadOrders().then(() => connectEventSource());
renderActivity();
updateNotificationControls();
