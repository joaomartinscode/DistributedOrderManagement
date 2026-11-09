"use strict";

const PRODUCTS_API_URL = "https://localhost:7128/api/products";
const ORDERS_API_URL = "https://localhost:7128/api/orders";

const messageElement = document.getElementById("message");
const productsTableBody = document.getElementById("productsTableBody");
const ordersTableBody = document.getElementById("ordersTableBody");
const productResult = document.getElementById("productResult");
const createOrderResult = document.getElementById("createOrderResult");
const orderResult = document.getElementById("orderResult");
const updateOrderResult = document.getElementById("updateOrderResult");

const createOrderItems = document.getElementById("createOrderItems");
const updateOrderItems = document.getElementById("updateOrderItems");
const updateOrderForm = document.getElementById("updateOrderForm");

let currentUpdateOrderId = null;

function showMessage(message, isError = false) {
	messageElement.textContent = message;
	messageElement.className = isError ? "error" : "success";
}

function formatPrice(value) {
	return Number(value).toFixed(2);
}

async function getJsonFromServer(url) {
	let response;

	try {
		response = await fetch(url, {
			method: "GET",
			headers: {
				Accept: "application/json",
			},
		});
	} catch {
		throw new Error("Unable to communicate with the API server.");
	}

	if (!response.ok) {
		switch (response.status) {
			case 400:
				throw new Error("Invalid request parameters.");
			case 404:
				throw new Error("Item not found.");
			case 500:
				throw new Error("The server could not complete the request.");
			default:
				throw new Error("The request could not be completed.");
		}
	}

	try {
		return await response.json();
	} catch {
		throw new Error("The server returned an invalid response.");
	}
}

async function sendJsonToServer(url, method, data) {
	let response;

	try {
		response = await fetch(url, {
			method: method,
			headers: {
				"Content-Type": "application/json",
				Accept: "application/json",
			},
			body: data ? JSON.stringify(data) : undefined,
		});
	} catch {
		throw new Error("Unable to communicate with the API server.");
	}

	if (!response.ok) {
		switch (response.status) {
			case 400:
				throw new Error("Invalid request parameters.");
			case 404:
				throw new Error("Order not found.");
			case 409:
				throw new Error("Conflict with existing resource.");
			case 503:
				throw new Error("Calculation service unavailable.");
			default:
				throw new Error("The request could not be completed.");
		}
	}

	if (response.status === 204) {
		return null;
	}

	try {
		return await response.json();
	} catch {
		return null;
	}
}

async function loadProducts(showMessageBanner = true) {
	try {
		const products = await getJsonFromServer(PRODUCTS_API_URL);
		displayProducts(products);

		if (showMessageBanner) {
			showMessage(`${products.length} product(s) loaded successfully.`);
		}
	} catch (error) {
		productsTableBody.replaceChildren();
		showMessage(error.message, true);
	}
}

function displayProducts(products) {
	productsTableBody.replaceChildren();

	for (const product of products) {
		const row = document.createElement("tr");

		const values = [
			product.id,
			product.designation,
			formatPrice(product.unitPrice) + " €",
		];

		for (const value of values) {
			const cell = document.createElement("td");
			cell.textContent = value;
			row.appendChild(cell);
		}

		productsTableBody.appendChild(row);
	}
}

async function findProductById(event) {
	event.preventDefault();

	const idValue = document.getElementById("productID").value;
	const id = Number(idValue);

	if (!Number.isSafeInteger(id) || id <= 0) {
		showMessage("Product ID must be a positive integer.", true);
		return;
	}

	productResult.textContent = "";

	try {
		const product = await getJsonFromServer(`${PRODUCTS_API_URL}/${id}`);
		displayProductResult(product);
		showMessage("Product found successfully.");
	} catch (error) {
		productResult.replaceChildren();
		showMessage(error.message, true);
	}
}

function displayProductResult(product) {
	const lines = [
		`Product ID: ${product.id}`,
		`Designation: ${product.designation}`,
		`Unit Price: ${formatPrice(product.unitPrice)} €`,
	];

	productResult.replaceChildren();

	for (const line of lines) {
		const paragraph = document.createElement("p");
		paragraph.textContent = line;
		productResult.appendChild(paragraph);
	}
}

function addOrderItem(itemsList, productId = "", quantity = 1) {
	const row = document.createElement("div");
	row.className = "item-row";

	row.innerHTML = `
        <label>Product ID:</label>
        <input type="number" class="item-product-id" min="1" step="1" value="${productId}" required />
        <label>Quantity:</label>
        <input type="number" class="item-quantity" min="1" step="1" value="${quantity}" required />
        <button type="button" class="btn-red">Remove</button>
    `;

	row.querySelector("button").addEventListener("click", () => row.remove());
	itemsList.appendChild(row);
}

function getOrderItems(itemsList) {
	const rows = itemsList.children;
	const items = [];

	for (const row of rows) {
		const productId = Number(row.querySelector(".item-product-id").value);
		const quantity = Number(row.querySelector(".item-quantity").value);

		if (productId <= 0 || quantity <= 0) {
			throw new Error("Product ID and Quantity must be positive numbers.");
		}

		items.push({ productId, quantity });
	}

	if (items.length === 0) {
		throw new Error("Please add at least one item to the order.");
	}

	return items;
}

function displayOrderResult(element, order) {
	const lines = [
		`Order ID: ${order.id}`,
		`Customer: ${order.customerName}`,
		`Date: ${new Date(order.date).toLocaleString()}`,
		`Subtotal: ${formatPrice(order.subtotal)} €`,
		`Discount: ${formatPrice(order.discount)} €`,
		`Total: ${formatPrice(order.total)} €`,
	];

	element.replaceChildren();

	for (const line of lines) {
		const paragraph = document.createElement("p");
		paragraph.textContent = line;
		element.appendChild(paragraph);
	}
}

async function createOrder(event) {
	event.preventDefault();

	const customerName = document.getElementById("customerName").value.trim();
	if (customerName === "") {
		showMessage("Customer name cannot be empty.", true);
		return;
	}

	createOrderResult.textContent = "";

	try {
		const items = getOrderItems(createOrderItems);
		const order = await sendJsonToServer(ORDERS_API_URL, "POST", {
			customerName,
			items,
		});

		displayOrderResult(createOrderResult, order);
		showMessage(`Order ${order.id} created successfully.`);

		document.getElementById("createOrderForm").reset();
		createOrderItems.replaceChildren();
		addOrderItem(createOrderItems);

		await loadOrders(false);
	} catch (error) {
		showMessage(error.message, true);
	}
}

async function loadOrders(showMessageBanner = true) {
	try {
		const orders = await getJsonFromServer(ORDERS_API_URL);
		displayOrders(orders);
		if (showMessageBanner) {
			showMessage(`${orders.length} order(s) loaded successfully.`);
		}
	} catch (error) {
		ordersTableBody.replaceChildren();
		showMessage(error.message, true);
	}
}

function displayOrders(orders) {
	ordersTableBody.replaceChildren();

	for (const order of orders) {
		const row = document.createElement("tr");
		const values = [
			order.id,
			order.customerName,
			new Date(order.date).toLocaleString(),
			formatPrice(order.subtotal) + " €",
			formatPrice(order.discount) + " €",
			formatPrice(order.total) + " €",
		];

		for (const value of values) {
			const cell = document.createElement("td");
			cell.textContent = value;
			row.appendChild(cell);
		}

		ordersTableBody.appendChild(row);
	}
}

async function findOrderById(event) {
	event.preventDefault();

	const idValue = document.getElementById("orderID").value;
	const id = Number(idValue);

	if (!Number.isSafeInteger(id) || id <= 0) {
		showMessage("Order ID must be a positive integer.", true);
		return;
	}

	orderResult.textContent = "";

	try {
		const order = await getJsonFromServer(`${ORDERS_API_URL}/${id}`);
		displayOrderResult(orderResult, order);
		showMessage(`Order ${order.id} found.`);
	} catch (error) {
		orderResult.replaceChildren();
		showMessage(error.message, true);
	}
}

async function loadOrderForUpdate(event) {
	event.preventDefault();

	const idValue = document.getElementById("updateOrderID").value;
	const id = Number(idValue);

	if (!Number.isSafeInteger(id) || id <= 0) {
		showMessage("Order ID must be a positive integer.", true);
		return;
	}

	updateOrderResult.textContent = "";

	try {
		const order = await getJsonFromServer(`${ORDERS_API_URL}/${id}`);
		currentUpdateOrderId = order.id;

		document.getElementById("updateCustomerName").value = order.customerName;
		updateOrderItems.replaceChildren();

		for (const item of order.items) {
			addOrderItem(updateOrderItems, item.productId, item.quantity);
		}

		updateOrderForm.classList.remove("hidden");
		showMessage(`Order ${order.id} loaded for editing.`);
	} catch (error) {
		updateOrderForm.classList.add("hidden");
		showMessage(error.message, true);
	}
}

async function submitUpdateOrder(event) {
	event.preventDefault();

	if (!currentUpdateOrderId) {
		showMessage("No order loaded for update.", true);
		return;
	}

	const customerName = document
		.getElementById("updateCustomerName")
		.value.trim();
	if (customerName === "") {
		showMessage("Customer name cannot be empty.", true);
		return;
	}

	updateOrderResult.textContent = "";

	try {
		const items = getOrderItems(updateOrderItems);
		const order = await sendJsonToServer(
			`${ORDERS_API_URL}/${currentUpdateOrderId}`,
			"PUT",
			{ customerName, items },
		);

		displayOrderResult(updateOrderResult, order);
		showMessage(`Order ${order.id} updated successfully.`);

		await loadOrders(false);
	} catch (error) {
		showMessage(error.message, true);
	}
}

async function deleteOrder(event) {
	event.preventDefault();

	const idValue = document.getElementById("deleteOrderID").value;
	const id = Number(idValue);

	if (!Number.isSafeInteger(id) || id <= 0) {
		showMessage("Order ID must be a positive integer.", true);
		return;
	}

	try {
		await sendJsonToServer(`${ORDERS_API_URL}/${id}`, "DELETE");
		showMessage(`Order ${id} deleted successfully.`);
		document.getElementById("deleteOrderID").value = "";

		if (currentUpdateOrderId === id) {
			updateOrderForm.classList.add("hidden");
			updateOrderForm.reset();
			updateOrderItems.replaceChildren();
			currentUpdateOrderId = null;
		}

		await loadOrders(false);
	} catch (error) {
		showMessage(error.message, true);
	}
}

document
	.getElementById("loadProductsButton")
	.addEventListener("click", () => loadProducts(true));
document
	.getElementById("productIdForm")
	.addEventListener("submit", findProductById);

document
	.getElementById("addItemButton")
	.addEventListener("click", () => addOrderItem(createOrderItems));
document
	.getElementById("createOrderForm")
	.addEventListener("submit", createOrder);

document
	.getElementById("loadOrdersButton")
	.addEventListener("click", () => loadOrders(true));
document
	.getElementById("orderIdForm")
	.addEventListener("submit", findOrderById);

document
	.getElementById("loadOrderForUpdateForm")
	.addEventListener("submit", loadOrderForUpdate);
document
	.getElementById("updateAddItemButton")
	.addEventListener("click", () => addOrderItem(updateOrderItems));
document
	.getElementById("updateOrderForm")
	.addEventListener("submit", submitUpdateOrder);

document
	.getElementById("deleteOrderForm")
	.addEventListener("submit", deleteOrder);

loadProducts(false);
loadOrders(false);
addOrderItem(createOrderItems);
