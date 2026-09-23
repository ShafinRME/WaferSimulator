#include <iostream>
#include <thread>
#include <mutex>
#include <condition_variable>
#include <queue>
#include <chrono>

// A thread-safe bounded queue, built by hand.
// This is what C#'s BlockingCollection<T> does internally.
template <typename T>
class BlockingQueue {
public:
    explicit BlockingQueue(size_t capacity) : capacity_(capacity) {}

    // Blocks if the queue is full (backpressure), just like BlockingCollection.Add
    void push(T item) {
        std::unique_lock<std::mutex> lock(mutex_);
        not_full_.wait(lock, [this] { return queue_.size() < capacity_ || done_; });
        if (done_) return;
        queue_.push(std::move(item));
        lock.unlock();
        not_empty_.notify_one();
    }

    // Blocks if the queue is empty. Returns false when done() was called and the queue is drained.
    bool pop(T& out) {
        std::unique_lock<std::mutex> lock(mutex_);
        not_empty_.wait(lock, [this] { return !queue_.empty() || done_; });
        if (queue_.empty() && done_) return false;
        out = std::move(queue_.front());
        queue_.pop();
        lock.unlock();
        not_full_.notify_one();
        return true;
    }

    // Equivalent to CompleteAdding() in C#
    void close() {
        {
            std::lock_guard<std::mutex> lock(mutex_);
            done_ = true;
        }
        not_empty_.notify_all();
        not_full_.notify_all();
    }

private:
    std::queue<T> queue_;
    size_t capacity_;
    bool done_ = false;
    std::mutex mutex_;
    std::condition_variable not_empty_;
    std::condition_variable not_full_;
};

int main() {
    BlockingQueue<int> q(5);   // small capacity, so backpressure is easy to see

    // Producer thread: makes 10 "scan points"
    std::thread producer([&q] {
        for (int i = 1; i <= 10; ++i) {
            std::cout << "  producing " << i << "\n";
            q.push(i);
            std::this_thread::sleep_for(std::chrono::milliseconds(50));
        }
        q.close();
        std::cout << "  producer done\n";
    });

    // Consumer thread: reads until the queue is closed and drained
    std::thread consumer([&q] {
        int value;
        int sum = 0;
        while (q.pop(value)) {
            std::cout << "    consuming " << value << "\n";
            sum += value;
            std::this_thread::sleep_for(std::chrono::milliseconds(120)); // slower than producer
        }
        std::cout << "    consumer done, sum = " << sum << "\n";
    });

    producer.join();
    consumer.join();

    std::cout << "Main thread finished.\n";
    return 0;
}
