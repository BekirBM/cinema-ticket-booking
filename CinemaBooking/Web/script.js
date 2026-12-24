// The movies, showtimes, seats and prices all come from the desktop app (see WebServer.cs)
let cinema = { movies: [], maxSeats: 10 };
let show = null;      // the chosen showtime: its id, seats and prices
let chosen = [];      // the chosen seats, for example { id: "F5", type: "Adult" }
let seatButtons = {}; // the button of every seat on the map, by seat id

const form = document.getElementById("booking-form");
const fullName = document.getElementById("full-name");
const movie = document.getElementById("movie");
const showtime = document.getElementById("showtime");
const seatArea = document.getElementById("seat-area");
const seatMap = document.getElementById("seat-map");
const ticketList = document.getElementById("ticket-list");
const bookButton = document.getElementById("book-button");
const confirmation = document.getElementById("confirmation");


function setText(id, text) {
    document.getElementById(id).textContent = text;
}

// Creates an element with a text and puts it inside its parent
function add(parent, tag, text, className) {
    const element = document.createElement(tag);
    element.textContent = text;
    element.className = className || "";
    parent.appendChild(element);
    return element;
}

function money(amount) {
    return Number(amount.toFixed(2)) + " TL";
}


// ---------- Talking to the desktop app ----------

// Asks the desktop app for something. If the app says no, the error has its message.
async function ask(url, options) {
    let response;
    try {
        response = await fetch(url, options);
    } catch (error) {
        showOffline(true);
        throw new Error("The cinema app is not running.");
    }
    showOffline(false);
    const answer = await response.json();
    if (!response.ok) {
        throw new Error(answer.error);
    }
    return answer;
}

function showOffline(offline) {
    const banner = document.getElementById("offline");
    if (!offline && !banner.hidden) {
        setText("seats-error", ""); // the app is back, so remove the old message
    }
    banner.hidden = !offline;
    setText("offline", offline ? "The cinema app is not running. Open the Lumen Cinema desktop app, then reload http://localhost:5080" : "");
}

async function loadCinema() {
    cinema = await ask("/api/cinema");
    showMovies();
    showPriceTable();
    fillMovieList();
}

async function loadSeats() {
    const id = showtime.value;
    if (id === "") {
        return;
    }

    let answer;
    try {
        answer = await ask("/api/seats?show=" + id);
    } catch (error) {
        if (id === showtime.value) {
            setText("seats-error", error.message);
        }
        return;
    }
    // The user may have picked another showtime while we were waiting
    if (id !== showtime.value) {
        return;
    }

    const isNewShow = show === null || show.id !== answer.id;
    show = answer;
    showtime.selectedOptions[0].textContent = show.label;
    if (isNewShow) {
        drawSeats();
    }

    // Somebody else may have booked one of the chosen seats
    const lost = chosen.filter(seat => findSeat(seat.id).booked);
    if (lost.length > 0) {
        chosen = chosen.filter(seat => !lost.includes(seat));
        setText("seats-error", "Sorry, " + lost.map(seat => seat.id).join(", ") + " was just booked by someone else.");
    }
    updateSeats();
    if (isNewShow || lost.length > 0) {
        showTickets();
    }
    showPrice();
}


// ---------- Movies and prices ----------

function showMovies() {
    const cards = document.getElementById("movie-cards");
    cards.replaceChildren();
    for (const item of cinema.movies) {
        const card = add(cards, "article", "");
        if (item.image !== "") {
            const image = add(card, "img", "");
            image.src = item.image;
            image.alt = "";
        } else {
            add(card, "div", item.title, "poster").setAttribute("aria-hidden", "true");
        }
        add(card, "h3", item.title);
        add(card, "p", item.genre + " · " + item.ageRating + " · " + item.duration, "details");
        add(card, "p", item.description);
    }
}

function showPriceTable() {
    const rows = document.getElementById("price-rows");
    rows.replaceChildren();
    for (const item of cinema.movies) {
        const row = add(rows, "tr", "");
        add(row, "td", item.title);
        add(row, "td", money(item.prices.Adult));
        add(row, "td", money(item.prices.Student));
        add(row, "td", item.prices.Child === undefined ? "Not allowed" : money(item.prices.Child));
    }
    setText("price-note", "Prices are for standard seats. VIP seats cost " + money(cinema.vipSurcharge) +
        " more and accessible seats cost " + money(cinema.accessibleDiscount) + " less.");
}

function addOption(list, value, text) {
    add(list, "option", text).value = value;
}

function fillMovieList() {
    movie.replaceChildren();
    addOption(movie, "", "Choose a movie");
    for (const item of cinema.movies) {
        if (item.shows.length > 0) {
            addOption(movie, item.id, item.title);
        }
    }
    fillShowtimeList();
}

function fillShowtimeList() {
    const item = cinema.movies.find(item => String(item.id) === movie.value);
    showtime.replaceChildren();
    addOption(showtime, "", item ? "Choose a showtime" : "Choose a movie first");
    for (const time of item ? item.shows : []) {
        addOption(showtime, time.id, time.label);
    }
    showtime.disabled = !item;
    clearSeats();
}


// ---------- Seat map ----------

function findSeat(id) {
    return show.seats.find(seat => seat.id === id);
}

function clearSeats() {
    show = null;
    chosen = [];
    seatArea.hidden = true;
    setText("seats-error", "");
    showTickets();
    showPrice();
}

// Draws one row of buttons for each row of seats, with an aisle in the middle
function drawSeats() {
    const seatsPerRow = Math.max(...show.seats.map(seat => seat.number));
    let row = null;
    seatButtons = {};
    seatMap.replaceChildren();
    for (const seat of show.seats) {
        if (seat.number === 1) {
            row = add(seatMap, "div", "", "row");
            add(row, "span", seat.row, "row-letter");
        }
        const button = add(row, "button", seat.number);
        button.type = "button";
        button.addEventListener("click", function () {
            toggleSeat(seat.id);
        });
        if (seat.number === seatsPerRow / 2) {
            add(row, "span", "", "aisle");
        }
        seatButtons[seat.id] = button;
    }
    seatArea.hidden = false;
}

function updateSeats() {
    for (const seat of show.seats) {
        const button = seatButtons[seat.id];
        const isChosen = chosen.some(item => item.id === seat.id);
        const look = seat.booked ? "booked" : isChosen ? "chosen" : seat.seatClass.toLowerCase();
        button.className = "seat " + look;
        button.disabled = seat.booked;
        button.setAttribute("aria-pressed", isChosen);
        button.setAttribute("aria-label", "Seat " + seat.id + ", " + seat.seatClass + (seat.booked ? ", booked" : ""));
        button.title = seat.id + " · " + (seat.booked ? "Booked" : seat.seatClass + " · " + money(show.prices[seat.seatClass].Adult));
    }
}

function toggleSeat(id) {
    confirmation.hidden = true;
    setText("seats-error", "");
    if (chosen.some(seat => seat.id === id)) {
        chosen = chosen.filter(seat => seat.id !== id);
    } else if (chosen.length >= cinema.maxSeats) {
        setText("seats-error", "You can book at most " + cinema.maxSeats + " seats.");
    } else {
        chosen.push({ id: id, type: "Adult" });
    }
    updateSeats();
    showTickets();
    showPrice();
}


// ---------- Price ----------

// One line for each chosen seat, where the user picks the ticket type
function showTickets() {
    ticketList.replaceChildren();
    document.getElementById("no-seats").hidden = chosen.length > 0;
    for (const seat of chosen) {
        const line = add(ticketList, "div", "", "ticket");
        const seatClass = findSeat(seat.id).seatClass;
        add(line, "span", seat.id + " " + seatClass);
        const types = add(line, "select", "");
        types.setAttribute("aria-label", "Ticket type for seat " + seat.id);
        for (const type in show.prices[seatClass]) {
            addOption(types, type, type);
        }
        types.value = seat.type;
        types.addEventListener("change", function () {
            seat.type = types.value;
            showPrice();
        });
    }
}

function calculatePrice() {
    let subtotal = 0;
    let total = 0;
    for (const seat of chosen) {
        const prices = show.prices[findSeat(seat.id).seatClass];
        subtotal = subtotal + prices.Adult;
        total = total + prices[seat.type];
    }
    return { subtotal: subtotal, discount: subtotal - total, total: total };
}

function showPrice() {
    const price = calculatePrice();
    setText("subtotal", money(price.subtotal));
    setText("discount", money(price.discount));
    setText("total", money(price.total));
}


// ---------- Checking the form ----------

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
    return showError(movie, movie.value === "" ? "Please choose a movie." : "");
}

function checkShowtime() {
    return showError(showtime, movie.value !== "" && showtime.value === "" ? "Please choose a showtime." : "");
}

function checkSeats() {
    if (show !== null && chosen.length === 0) {
        setText("seats-error", "Please choose at least one seat.");
    }
    return chosen.length > 0;
}


// ---------- Events ----------

form.addEventListener("input", function () {
    confirmation.hidden = true;
});

fullName.addEventListener("change", checkName);

movie.addEventListener("change", function () {
    checkMovie();
    showError(showtime, "");
    fillShowtimeList();
});

showtime.addEventListener("change", function () {
    checkShowtime();
    clearSeats();
    loadSeats();
});

form.addEventListener("submit", async function (event) {
    event.preventDefault();
    const nameOk = checkName();
    const movieOk = checkMovie();
    const showtimeOk = checkShowtime();
    const seatsOk = checkSeats();
    if (!nameOk || !movieOk || !showtimeOk || !seatsOk) {
        confirmation.hidden = true;
        const wrong = form.querySelector(".invalid") || seatMap.querySelector("button:enabled");
        if (wrong) {
            wrong.focus();
        }
        return;
    }

    bookButton.disabled = true;
    try {
        const booking = await ask("/api/bookings", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ showId: show.id, name: fullName.value.trim(), seats: chosen })
        });
        setText("booked-code", booking.code);
        setText("booked-name", booking.name);
        setText("booked-movie", booking.movie);
        setText("booked-show", booking.show);
        setText("booked-seats", booking.seats.join(", "));
        setText("booked-total", money(booking.total));
        chosen = [];
        showTickets();
        setText("seats-error", "");
        await loadSeats();
        confirmation.hidden = false;
        confirmation.scrollIntoView({ block: "nearest" });
    } catch (error) {
        await loadSeats();
        setText("seats-error", error.message);
    }
    bookButton.disabled = false;
});

form.addEventListener("reset", function () {
    confirmation.hidden = true;
    setTimeout(function () {
        showError(fullName, "");
        showError(movie, "");
        showError(showtime, "");
        fillShowtimeList();
    }, 0);
});


// Start the page, then check the seats every 5 seconds, so seats sold at the desk turn red here too
showPrice();
loadCinema().catch(function (error) {
    console.log(error.message);
});
setInterval(loadSeats, 5000);
