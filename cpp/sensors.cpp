#include <iostream>
#include <vector>
#include <memory>
#include <cmath>
#include <stdexcept>

// Abstract base class: any sensor the tool might have.
// A pure virtual function (= 0) means Sensor itself can never be instantiated directly.
class Sensor {
public:
    Sensor(std::string name) : name_(std::move(name)) {
        std::cout << "  [ctor] " << name_ << " initialized\n";
    }

    // A virtual destructor is MANDATORY in a base class meant to be used
    // polymorphically. Without it, deleting a derived object through a
    // Sensor* would only run Sensor's destructor, leaking derived resources.
    virtual ~Sensor() {
        std::cout << "  [dtor] " << name_ << " shut down\n";
    }

    // Pure virtual: every derived sensor MUST implement this.
    virtual double read() = 0;

    const std::string& name() const { return name_; }

    // Not virtual, and not overridden — every sensor logs the same way.
    void report() {
        std::cout << "    " << name_ << ": " << read() << "\n";
    }

protected:
    std::string name_;
};

// A laser deflection sensor, like the one in your C# WaferScanner.
class LaserSensor : public Sensor {
public:
    LaserSensor(std::string name, double trueBow)
        : Sensor(std::move(name)), true_bow_(trueBow), angle_(0.0) {}

    double read() override {
        // Same paraboloid model as your C# scanner, simplified to 1D.
        angle_ += 0.3;
        double noise = std::sin(angle_ * 7.0) * 0.3;   // deterministic "noise" for repeatable output
        return true_bow_ * std::cos(angle_) + noise;
    }

private:
    double true_bow_;
    double angle_;
};

// A temperature probe: different physical quantity, same interface.
class TemperatureSensor : public Sensor {
public:
    TemperatureSensor(std::string name, double baseline)
        : Sensor(std::move(name)), baseline_(baseline), reading_count_(0) {}

    double read() override {
        ++reading_count_;
        return baseline_ + 0.05 * reading_count_;   // slow drift upward
    }

private:
    double baseline_;
    int reading_count_;
};

int main() {
    std::cout << "Building sensor array:\n";

    // vector of unique_ptr<Sensor>: OWNS the objects, and automatically
    // deletes them when the vector goes out of scope. No manual delete anywhere.
    std::vector<std::unique_ptr<Sensor>> sensors;

    sensors.push_back(std::make_unique<LaserSensor>("Laser-1", 12.0));
    sensors.push_back(std::make_unique<LaserSensor>("Laser-2", -23.0));
    sensors.push_back(std::make_unique<TemperatureSensor>("Temp-1", 22.0));

    std::cout << "\nPolling all sensors (polymorphism in action):\n";
    for (int round = 1; round <= 3; ++round) {
        std::cout << "  round " << round << ":\n";
        for (auto& sensor : sensors) {
            // sensor is unique_ptr<Sensor>, but sensor->read() calls the
            // DERIVED class's read(), chosen at runtime via the vtable.
            sensor->report();
        }
    }

    std::cout << "\nEnd of main() reached. Destructors run automatically now:\n";
    return 0;
    // No delete needed anywhere. Each unique_ptr's destructor runs here,
    // in reverse order of construction, calling each Sensor's virtual
    // destructor -> which correctly calls the DERIVED destructor first
    // (none of ours do extra cleanup, but this is why it matters).
}
