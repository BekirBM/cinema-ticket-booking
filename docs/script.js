// Prices from the table, in TL
const prices = {
    "The Lost City": 200,
    "Space Adventure": 250,
    "The Last Journey": 300
};
const studentDiscount = 10; 
const maxTickets = 10;

const form = document.getElementById("booking-form");
const fullName = document.getElementById("full-name");
const movie = document.getElementById("movie");
const tickets = document.getElementById("tickets");
const student = document.getElementById("student");
const confirmation = document.getElementById("confirmation");


function setText(id, text) {
    document.getElementById(id).textContent = text;
}


function showError(field, message) {
    setText(field.id + "-error", message);
    field.classList.toggle("invalid", message !== "");
    return message === "";
}

function checkName() {
    const name = fullName.value.trim();
    if (name.length < 3) {
        return showError(fullName, "Please enter your full name.");
    }
    if (/\d/.test(name)) {
        return showError(fullName, "A name cannot contain numbers.");
    }
    return showError(fullName, "");
}

function checkMovie() {
    if (movie.value === "") {
        return showError(movie, "Please choose a movie.");
    }
    return showError(movie, "");
}

function checkTickets() {
    const count = Number(tickets.value);
    if (!Number.isInteger(count) || count < 1 || count > maxTickets) {
        return showError(tickets, "Please enter a whole number from 1 to " + maxTickets + ".");
    }
    return showError(tickets, "");
}


function calculatePrice() {
    let subtotal = 0;
    if (movie.value !== "" && checkTickets()) {
        subtotal = prices[movie.value] * Number(tickets.value);
    }

    let discount = 0;
    if (student.checked) {
        discount = subtotal * studentDiscount / 100;
    }

    return { subtotal: subtotal, discount: discount, total: subtotal - discount };
}

function showPrice() {
    const price = calculatePrice();
    setText("subtotal", price.subtotal + " TL");
    setText("discount", price.discount + " TL");
    setText("total", price.total + " TL");
}



// Update the price every time something in the form changes
form.addEventListener("input", function () {
    confirmation.hidden = true;
    showPrice();
});

// Check each field when the user finishes with it
fullName.addEventListener("change", checkName);
movie.addEventListener("change", checkMovie);
tickets.addEventListener("input", checkTickets);

form.addEventListener("submit", function (event) {
    event.preventDefault(); 
    const nameOk = checkName();
    const movieOk = checkMovie();
    const ticketsOk = checkTickets();
    if (!nameOk || !movieOk || !ticketsOk) {
        confirmation.hidden = true;
        form.querySelector(".invalid").focus();
        return;
    }

    const price = calculatePrice();
    setText("booked-name", fullName.value.trim());
    setText("booked-movie", movie.value);
    setText("booked-tickets", Number(tickets.value));
    setText("booked-discount", student.checked ? "Yes (" + studentDiscount + "%)" : "No");
    setText("booked-total", price.total + " TL");
    confirmation.hidden = false;
    confirmation.scrollIntoView({ block: "nearest" });
});

form.addEventListener("reset", function () {
    confirmation.hidden = true;
    setTimeout(function () {
        showError(fullName, "");
        showError(movie, "");
        showError(tickets, "");
        showPrice();
    }, 0);
});

showPrice();
